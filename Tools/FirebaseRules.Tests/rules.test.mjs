import {readFileSync} from 'node:fs';
import {test, before, after} from 'node:test';
import {initializeTestEnvironment,assertFails,assertSucceeds} from '@firebase/rules-unit-testing';
import {collection,query,where,orderBy,limit,getDocs,documentId,doc,setDoc,getDoc,updateDoc,deleteDoc,serverTimestamp,Timestamp,runTransaction} from 'firebase/firestore';
let env;
before(async()=>{env=await initializeTestEnvironment({projectId:'demo-flood-rewards',firestore:{host:'127.0.0.1',port:8185,rules:readFileSync('../../firestore.rules','utf8')}});});
after(async()=>{await env.cleanup();});
const ctx=(uid)=>env.authenticatedContext(uid,{firebase:{sign_in_provider:'playgames.google.com',identities:{'playgames.google.com':['pg-'+uid]}}}).firestore();
const amounts={coins:45,diamonds:2,colorMerge:1,smartHint:0,colorBlast:0,undo:0,autoSolver:0};
const grant=()=>({version:1,title:'Gift',message:'Thanks',enabled:true,createdAt:Timestamp.fromMillis(Date.now()-10000),rewards:amounts});
const receipt=(id,op='a'.repeat(32))=>({version:1,uid:'alice',rewardId:id,operationId:op,installationId:'b'.repeat(32),fingerprint:'c'.repeat(64),rewards:amounts,state:'reserved',reservedAt:serverTimestamp(),appliedAt:null});
const profile=()=>({uid:'alice',playGamesPlayerId:'native-alice',firebasePlayGamesProviderId:'pg-alice',provider:'playgames.google.com',createdAt:serverTimestamp(),firebaseAccountCreatedAt:null,lastActiveAt:serverTimestamp(),displayName:'Player',username:'',photoUrl:'',application:{version:'1.0',buildVersion:'1',platform:'Android',operatingSystem:'Android',device:'device'},summary:{clientReported:true,tutorialCompleted:true,completedLevels:1,byMode:[1,0,0],byDifficulty:[1,0,0,0],stars:3,optionalGoals:2,achievementMilestones:1,achievementIdsWithEarnedMilestones:1,totalScore:100,coins:200,diamonds:5,inventory:[3,3,3,3,0]}});
async function seed(id,data=grant()){await env.withSecurityRulesDisabled(async c=>setDoc(doc(c.firestore(),'personal_rewards/alice/grants/'+id),data));}
test('own profile create/update allowed; immutable identity and undeclared privileges denied',async()=>{
 const db=ctx('alice'),ref=doc(db,'players/alice');await assertSucceeds(setDoc(ref,profile()));
 await assertSucceeds(updateDoc(ref,{displayName:'Changed',lastActiveAt:serverTimestamp()}));
 await assertFails(updateDoc(ref,{createdAt:serverTimestamp(),firebaseAccountCreatedAt:null,lastActiveAt:serverTimestamp()}));
 await assertFails(updateDoc(ref,{playGamesPlayerId:'pg-bob',lastActiveAt:serverTimestamp()}));
 await assertFails(updateDoc(ref,{firebasePlayGamesProviderId:'pg-bob',lastActiveAt:serverTimestamp()}));
 await assertFails(updateDoc(ref,{role:'Tester',lastActiveAt:serverTimestamp()}));
 await assertFails(deleteDoc(ref));await assertFails(getDoc(doc(ctx('bob'),'players/alice')));
 await assertFails(getDoc(doc(env.unauthenticatedContext().firestore(),'players/alice')));
});
test('roles and grants are administrator-only; other accounts cannot read',async()=>{
 await seed('readonly');const db=ctx('alice');await assertSucceeds(getDoc(doc(db,'personal_rewards/alice/grants/readonly')));
 await assertFails(setDoc(doc(db,'personal_rewards/alice/grants/forged'),grant()));
 await assertFails(updateDoc(doc(db,'personal_rewards/alice/grants/readonly'),{enabled:false}));
 await assertFails(deleteDoc(doc(db,'personal_rewards/alice/grants/readonly')));
 await assertFails(setDoc(doc(db,'player_roles/alice'),{role:'Tester'}));
 await assertFails(getDoc(doc(ctx('bob'),'personal_rewards/alice/grants/readonly')));
});
test('receipt lifecycle is strict and completed receipts cannot be reset or stolen',async()=>{
 await seed('lifecycle');const ref=doc(ctx('alice'),'reward_receipts/alice/claims/lifecycle');
 await assertSucceeds(setDoc(ref,receipt('lifecycle')));
 await assertFails(updateDoc(ref,{operationId:'d'.repeat(32)}));
 await assertFails(updateDoc(ref,{installationId:'d'.repeat(32)}));
 await assertFails(updateDoc(ref,{state:'applied',appliedAt:serverTimestamp(),rewards:{...amounts,coins:999}}));
 await assertSucceeds(updateDoc(ref,{state:'applied',appliedAt:serverTimestamp()}));
 await assertFails(setDoc(ref,receipt('lifecycle')));await assertFails(deleteDoc(ref));
 await assertFails(getDoc(doc(ctx('bob'),'reward_receipts/alice/claims/lifecycle')));
});
test('reject missing, disabled, expired, malformed, inflated and negative grants/receipts',async()=>{
 const db=ctx('alice');await assertFails(setDoc(doc(db,'reward_receipts/alice/claims/missing'),receipt('missing')));
 for(const [id,data] of [['disabled',{...grant(),enabled:false}],['expired',{...grant(),expiresAt:Timestamp.fromMillis(Date.now()-1000)}],['negative',{...grant(),rewards:{...amounts,coins:-1}}],['float',{...grant(),rewards:{...amounts,coins:1.5}}],['unknown',{...grant(),rewards:{...amounts,admin:1}}]]){await seed(id,data);await assertFails(setDoc(doc(db,'reward_receipts/alice/claims/'+id),receipt(id)));}
 await seed('inflated');await assertFails(setDoc(doc(db,'reward_receipts/alice/claims/inflated'),{...receipt('inflated'),rewards:{...amounts,coins:46}}));
});
test('two devices race to reserve once; second cannot replace winning ownership',async()=>{
 await seed('race');const devices=[ctx('alice'),ctx('alice')];
 const outcomes=await Promise.all(devices.map((db,i)=>runTransaction(db,async tx=>{const r=doc(db,'reward_receipts/alice/claims/race');const d=await tx.get(r);if(d.exists())return false;tx.set(r,receipt('race',(i?'d':'e').repeat(32)));return true;})));
 if(outcomes.filter(Boolean).length!==1)throw Error('Expected exactly one winning reservation');
});

test('separate native and token provider namespaces; forged identities and legacy migration denied',async()=>{
 const db=ctx('different'),ref=doc(db,'players/different');
 const valid={...profile(),uid:'different',playGamesPlayerId:'native-A',firebasePlayGamesProviderId:'pg-different'};
 await assertSucceeds(setDoc(ref,valid));
 await assertSucceeds(updateDoc(ref,{displayName:'Still valid',lastActiveAt:serverTimestamp()}));
 await assertFails(updateDoc(ref,{firebasePlayGamesProviderId:'native-A',lastActiveAt:serverTimestamp()}));
 await assertFails(updateDoc(ref,{playGamesPlayerId:'new-native',lastActiveAt:serverTimestamp()}));
 const forged=ctx('forged');await assertFails(setDoc(doc(forged,'players/forged'),{...profile(),uid:'forged',firebasePlayGamesProviderId:'pg-different'}));
 const wrong=env.authenticatedContext('wrong',{firebase:{sign_in_provider:'google.com',identities:{'playgames.google.com':['pg-wrong']}}}).firestore();
 await assertFails(setDoc(doc(wrong,'players/wrong'),{...profile(),uid:'wrong',firebasePlayGamesProviderId:'pg-wrong'}));
 const legacy={...profile(),uid:'legacy'};delete legacy.firebasePlayGamesProviderId;
 await env.withSecurityRulesDisabled(async c=>setDoc(doc(c.firestore(),'players/legacy'),{...legacy,createdAt:Timestamp.now(),lastActiveAt:Timestamp.now()}));
 await assertFails(updateDoc(doc(ctx('legacy'),'players/legacy'),{displayName:'No silent migration',lastActiveAt:serverTimestamp()}));
 await assertFails(updateDoc(doc(ctx('legacy'),'players/legacy'),{firebasePlayGamesProviderId:'pg-legacy',lastActiveAt:serverTimestamp()}));
});

const announcementQuery=(db,path,maximum=31)=>query(collection(db,path),where('enabled','==',true),orderBy('priority','desc'),orderBy('createdAt','desc'),orderBy(documentId()),limit(maximum));
async function announcementSeed(path,data={}){await env.withSecurityRulesDisabled(async c=>setDoc(doc(c.firestore(),path),{enabled:true,priority:5,createdAt:Timestamp.now(),title:'News',...data}));}
test('announcement global enabled bounded queries; authentication and all client writes protected',async()=>{
 await announcementSeed('announcements/news');await announcementSeed('announcements/hidden',{enabled:false});const db=ctx('alice');
 await assertSucceeds(getDocs(announcementQuery(db,'announcements')));await assertSucceeds(getDoc(doc(db,'announcements/news')));
 await assertFails(getDoc(doc(db,'announcements/hidden')));await assertFails(getDocs(collection(db,'announcements')));
 await assertFails(getDocs(announcementQuery(db,'announcements',102)));
 await assertFails(getDocs(announcementQuery(env.unauthenticatedContext().firestore(),'announcements')));
 const wrong=env.authenticatedContext('alice',{firebase:{sign_in_provider:'google.com'}}).firestore();await assertFails(getDocs(announcementQuery(wrong,'announcements')));
 for(const path of ['announcements/news','tester_announcements/news','personal_announcements/alice/messages/news']){await assertFails(setDoc(doc(db,path),{enabled:true}));await assertFails(updateDoc(doc(db,path),{title:'forged'}));await assertFails(deleteDoc(doc(db,path)));}
});
test('tester announcement role is trusted, missing and revoked roles deny access',async()=>{
 await announcementSeed('tester_announcements/news');const db=ctx('tester');await assertFails(getDocs(announcementQuery(db,'tester_announcements')));
 await env.withSecurityRulesDisabled(c=>setDoc(doc(c.firestore(),'player_roles/tester'),{role:'Player'}));await assertFails(getDoc(doc(db,'tester_announcements/news')));
 await env.withSecurityRulesDisabled(c=>setDoc(doc(c.firestore(),'player_roles/tester'),{role:'Tester'}));await assertSucceeds(getDocs(announcementQuery(db,'tester_announcements')));
 await env.withSecurityRulesDisabled(c=>deleteDoc(doc(c.firestore(),'player_roles/tester')));await assertFails(getDoc(doc(db,'tester_announcements/news')));
});
test('personal announcements are Firebase UID scoped and require enabled bounded queries',async()=>{
 await announcementSeed('personal_announcements/alice/messages/news');await assertSucceeds(getDocs(announcementQuery(ctx('alice'),'personal_announcements/alice/messages')));
 await assertFails(getDocs(announcementQuery(ctx('bob'),'personal_announcements/alice/messages')));await assertFails(getDoc(doc(ctx('bob'),'personal_announcements/alice/messages/news')));
 await assertFails(getDocs(query(collection(ctx('alice'),'personal_announcements/alice/messages'),limit(30))));
});
