import fs from 'node:fs/promises';
import path from 'node:path';
import {randomBytes} from 'node:crypto';
import {atomic} from './store.mjs';
import {hash,isDigest} from '../protocol/integrity.js';
import {accountScript} from '../src/wallet-verifier.js';
import {NETWORKS} from '../protocol/network.js';
import {
 ORBIT_VERSION,ORBIT_PROTOCOL,ORBIT_AUTH_PROTOCOL,ORBIT_PLAN,ORBIT_PRICE_SOMPI,orbitPaymentPayload,ORBIT_AUTH_TTL_MS,ORBIT_SESSION_TTL_MS,ORBIT_LIMITS,
 orbitAuthMessage,verifyOrbitWalletSignature,orbitLicenseMessage,verifyOrbitLicense,pilotOrbitLicense,orbitLicenseActive,
 isOrbitProjectId,isOrbitAppKey,isOrbitCollection,isOrbitRecordId,normalizeOrbitOrigin,validateOrbitOwner,
 validateOrbitCiphertext,validateOrbitIv
} from '../protocol/orbit.js';

const operatorOnly=ctx=>{if(!ctx?.operator)throw Error('ORBIT_OPERATOR_REQUIRED');};
const cleanName=value=>{
 if(typeof value!=='string'||value.trim().length<1||value.trim().length>80)throw Error('ORBIT_INVALID_PROJECT');
 return value.trim();
};
const projectFields='appKey,appOrigin,collections,createdAt,id,license,name,owner,stats,updatedAt,version';
const licenseFields='expiresAt,issuedAt,plan,price,status';
const licensePaymentFields='expiresAt,issuedAt,payment,plan,price,status';

export class OrbitStore{
 constructor(store){
  this.store=store;this.root=store.base('orbit');this.projects=new Map();this.challenges=new Map();this.sessions=new Map();this.rates=new Map();this.queue=Promise.resolve();
 }
 serialized(action){const next=this.queue.then(action);this.queue=next.catch(()=>{});return next;}
 directory(projectId){return path.join(this.root,'projects',projectId);}
 recordFile(projectId,walletHash,collection,id){return path.join(this.directory(projectId),'records',walletHash,collection,id+'.json');}
 userFile(projectId,walletHash){return path.join(this.directory(projectId),'users',walletHash+'.json');}
 projectFile(projectId){return path.join(this.root,'projects',projectId+'.json');}
 async init(){
  await fs.mkdir(path.join(this.root,'projects'),{recursive:true,mode:0o700});
  for(const entry of await fs.readdir(path.join(this.root,'projects'),{withFileTypes:true})){
   if(!entry.isFile()||!entry.name.endsWith('.json'))continue;
   const project=JSON.parse(await fs.readFile(path.join(this.root,'projects',entry.name),'utf8'));
   this.validateProject(project);
   if(project.id+'.json'!==entry.name)throw Error('INVALID_ORBIT_PROJECT');
   this.projects.set(project.id,project);
  }
  return this;
 }
 validateProject(project){
  const license=project?.license,licenseKey=license&&typeof license==='object'?Object.keys(license).sort().join(','):'',payment=license?.payment;
  if(project?.version!==1||Object.keys(project).sort().join(',')!==projectFields||!isOrbitProjectId(project.id)||
     typeof project.name!=='string'||project.name.length<1||project.name.length>80||!isDigest(project.appKey)||
     !Number.isSafeInteger(project.createdAt)||!Number.isSafeInteger(project.updatedAt)||
     !project.stats||!Number.isSafeInteger(project.stats.users)||!Number.isSafeInteger(project.stats.records)||
     !Number.isSafeInteger(project.stats.bytes)||!project.collections||typeof project.collections!=='object'||Array.isArray(project.collections)||
     !license||![licenseFields,licensePaymentFields].includes(licenseKey)||
     !['pilot','active'].includes(license.status)||!Number.isSafeInteger(license.issuedAt)||
     !Number.isSafeInteger(license.expiresAt)||license.plan!==ORBIT_PLAN.id||
     license.price?.testnet!==ORBIT_PLAN.testnetPrice||license.price?.mainnet!==ORBIT_PLAN.mainnetPrice||
     payment&&(!isDigest(payment.transactionId)||payment.amountSompi!==ORBIT_PRICE_SOMPI||payment.treasuryAddress!==NETWORKS['testnet-10'].treasury||!Number.isSafeInteger(payment.paidAt)))throw Error('INVALID_ORBIT_PROJECT');
  normalizeOrbitOrigin(project.appOrigin);
  try{accountScript(project.owner,{testnetOnly:true});}catch{throw Error('INVALID_ORBIT_PROJECT');}
  if(!isOrbitAppKey(project.appKey))throw Error('INVALID_ORBIT_PROJECT');
  return project;
 }
 async writeProject(project){await atomic(this.projectFile(project.id),JSON.stringify(project)+'\n');this.projects.set(project.id,project);return project;}
 publicProject(project){return {id:project.id,name:project.name,owner:project.owner,appOrigin:project.appOrigin,appKey:project.appKey,createdAt:project.createdAt,updatedAt:project.updatedAt,license:project.license,stats:project.stats,collections:project.collections};}
 requireProject(id){const project=this.projects.get(id);if(!project)throw Error('ORBIT_PROJECT_NOT_FOUND');if(!orbitLicenseActive(project.license,{now:this.store.now()}))throw Error('ORBIT_PROJECT_EXPIRED');return project;}
 requireOperator(ctx){operatorOnly(ctx);}
 limit(ip,bucket,maximum){
  const now=this.store.now(),key=bucket+':'+ip,bucketState=this.rates.get(key);
  if(!bucketState||now-bucketState.start>=60000){this.rates.set(key,{start:now,count:1});return;}
  if(++bucketState.count>maximum)throw Error('ORBIT_RATE_LIMIT');
 }
 async listProjects(ctx){
  operatorOnly(ctx);return {projects:[...this.projects.values()].map(project=>this.publicProject(project)).sort((a,b)=>b.updatedAt-a.updatedAt)};
 }
 async createProject(args,ctx){
  operatorOnly(ctx);
  const name=cleanName(args.name),owner=args.owner;
  try{accountScript(owner,{testnetOnly:true});}catch{throw Error('ORBIT_INVALID_OWNER');}
  const appOrigin=normalizeOrbitOrigin(args.appOrigin);
  if(this.projects.size>=ORBIT_LIMITS.projects)throw Error('ORBIT_PROJECT_LIMIT');
  const now=this.store.now(),id=randomBytes(16).toString('hex'),appKey=randomBytes(32).toString('hex');
  let license=pilotOrbitLicense(id,owner,now);
  if(args.license){
   const body=verifyOrbitLicense(args.license,{projectId:id,owner,now});
   license={status:'active',plan:body.plan,issuedAt:body.issuedAt,expiresAt:body.expiresAt,price:body.price};
  }
  const project={version:1,id,name,owner,appOrigin,appKey,createdAt:now,updatedAt:now,license,stats:{users:0,records:0,bytes:0,lastActivityAt:null},collections:{}};
  this.validateProject(project);
  await fs.mkdir(this.directory(id),{recursive:true,mode:0o700});
  await fs.mkdir(path.join(this.directory(id),'records'),{recursive:true,mode:0o700});
  await fs.mkdir(path.join(this.directory(id),'users'),{recursive:true,mode:0o700});
  await this.writeProject(project);
  return {project:this.publicProject(project)};
 }
 async projectStats(args,ctx){
  operatorOnly(ctx);const project=this.projects.get(args.projectId);if(!project)throw Error('ORBIT_PROJECT_NOT_FOUND');
  return {project:this.publicProject(project),pricing:{...ORBIT_PLAN,currencyTestnet:'tKAS',currencyMainnet:'KAS'}};
 }
 async activateLicense(args,ctx){
  operatorOnly(ctx);const project=this.projects.get(args.projectId);if(!project)throw Error('ORBIT_PROJECT_NOT_FOUND');
  const body=verifyOrbitLicense(args.license,{projectId:project.id,owner:project.owner,now:this.store.now()});
  const next={...project,license:{status:'active',plan:body.plan,issuedAt:body.issuedAt,expiresAt:body.expiresAt,price:body.price},updatedAt:this.store.now()};
  await this.writeProject(next);return {project:this.publicProject(next)};
 }
 async activatePayment(args,ctx){
  operatorOnly(ctx);
  const project=this.projects.get(args.projectId);if(!project)throw Error('ORBIT_PROJECT_NOT_FOUND');
  if(!this.store.rpc?.verifyOrbit)throw Error('PEER_PAYMENT_RPC_REQUIRED');
  if(args.plan?.projectId!==project.id||args.plan?.address!==project.owner)throw Error('ORBIT_PAYMENT_CONTEXT_CHANGED');
  const confirmation=await this.store.rpc.verifyOrbit(args.plan,args.signedJson,project.id);
  const transactionId=args.plan.transactionId;
  for(const item of this.projects.values())if(item.license.payment?.transactionId===transactionId)throw Error('ORBIT_LICENSE_INVALID');
  const now=this.store.now(),base=orbitLicenseActive(project.license,{now})?project.license.expiresAt:now;
  const license={status:'active',plan:ORBIT_PLAN.id,issuedAt:now,expiresAt:base+ORBIT_PLAN.months*30*24*60*60*1000,price:{testnet:ORBIT_PLAN.testnetPrice,mainnet:ORBIT_PLAN.mainnetPrice},payment:{transactionId,amountSompi:ORBIT_PRICE_SOMPI,treasuryAddress:args.plan.treasuryAddress,paidAt:now}};
  const next={...project,license,updatedAt:now};this.validateProject(next);await this.writeProject(next);
  return {project:this.publicProject(next),confirmation};
 }
 async deleteProject(args,ctx){
  operatorOnly(ctx);const project=this.projects.get(args.projectId);if(!project)throw Error('ORBIT_PROJECT_NOT_FOUND');
  await fs.rm(this.directory(project.id),{recursive:true,force:true});
  await fs.rm(this.projectFile(project.id),{force:true});
  this.projects.delete(project.id);return {deleted:true,projectId:project.id};
 }
 allowOrigin(project,origin){
  if(typeof origin!=='string')return false;
  try{return normalizeOrbitOrigin(origin)===project.appOrigin;}catch{return false;}
 }
 async challenge(args,ctx){
  const project=this.requireProject(args.projectId);
  if(args.appKey!==project.appKey)throw Error('ORBIT_APP_KEY_INVALID');
  const origin=ctx?.origin;
  if(!this.allowOrigin(project,origin))throw Error('ORBIT_ORIGIN_DENIED');
  this.limit(ctx?.ip||'unknown','challenge',30);
  const address=args.address,publicKey=args.publicKey;
  validateOrbitOwner(address,publicKey);
  const now=this.store.now();
  const body={version:1,protocol:ORBIT_AUTH_PROTOCOL,nodeId:this.store.nodeId,projectId:project.id,address,publicKey,origin,nonce:randomBytes(32).toString('hex'),issuedAt:now,expiresAt:now+ORBIT_AUTH_TTL_MS};
  const message=orbitAuthMessage(body);
  this.challenges.set(body.nonce,{body,message,expiresAt:body.expiresAt,ip:ctx?.ip||'unknown'});
  return {body,message};
 }
 async auth(args,ctx){
  this.limit(ctx?.ip||'unknown','auth',30);
  const challenge=this.challenges.get(args.nonce);
  if(!challenge)throw Error('ORBIT_CHALLENGE_INVALID');
  this.challenges.delete(args.nonce);
  if(challenge.expiresAt<=this.store.now())throw Error('ORBIT_CHALLENGE_EXPIRED');
  if(challenge.ip!==(ctx?.ip||'unknown'))throw Error('ORBIT_CHALLENGE_INVALID');
  verifyOrbitWalletSignature(challenge.message,args.signature,challenge.body.publicKey);
  const now=this.store.now(),token=randomBytes(32).toString('hex'),project=this.requireProject(challenge.body.projectId);
  const session={projectId:project.id,address:challenge.body.address,publicKey:challenge.body.publicKey,expiresAt:now+ORBIT_SESSION_TTL_MS};
  this.sessions.set(hash(token),session);
  return {token,expiresAt:session.expiresAt,projectId:project.id,address:session.address};
 }
 session(token){
  if(typeof token!=='string'||!isDigest(token))throw Error('ORBIT_SESSION_REQUIRED');
  const key=hash(token),session=this.sessions.get(key);
  if(!session)throw Error('ORBIT_SESSION_REQUIRED');
  if(session.expiresAt<=this.store.now()){this.sessions.delete(key);throw Error('ORBIT_SESSION_EXPIRED');}
  const project=this.requireProject(session.projectId);
  session.expiresAt=this.store.now()+ORBIT_SESSION_TTL_MS;
  return {session,project};
 }
 async readUser(projectId,wallet){
  const file=this.userFile(projectId,hash(wallet));
  try{return {user:JSON.parse(await fs.readFile(file,'utf8')),exists:true};}catch(error){if(error.code!=='ENOENT')throw error;return {user:{version:1,wallet,createdAt:this.store.now(),lastActivityAt:this.store.now(),records:0,bytes:0},exists:false};}
 }
 async writeUser(projectId,user){await atomic(this.userFile(projectId,hash(user.wallet)),JSON.stringify(user)+'\n');}
 async put(args){
  const {session,project}=this.session(args.token);
  if(!isOrbitCollection(args.collection)||!isOrbitRecordId(args.id))throw Error('ORBIT_RECORD_INVALID');
  const size=validateOrbitCiphertext(args.ciphertext);validateOrbitIv(args.iv);
  return this.serialized(async()=>{
   const current=this.requireProject(session.projectId),walletHash=hash(session.address),file=this.recordFile(project.id,walletHash,args.collection,args.id);
   let previous=null;try{previous=JSON.parse(await fs.readFile(file,'utf8'));}catch(error){if(error.code!=='ENOENT')throw error;}
   if(previous&&(previous.wallet!==session.address||previous.collection!==args.collection||previous.id!==args.id))throw Error('ORBIT_RECORD_INVALID');
   const oldSize=previous?.ciphertext?Buffer.from(previous.ciphertext,'base64').length:0;
   const {user,exists:userExists}=await this.readUser(project.id,session.address),isNewRecord=!previous;
   if(isNewRecord&&user.records>=ORBIT_LIMITS.recordsPerUser)throw Error('ORBIT_RECORD_LIMIT');
   if(!userExists&&current.stats.users>=ORBIT_LIMITS.users)throw Error('ORBIT_QUOTA_EXCEEDED');
   if(current.stats.bytes+size-oldSize>ORBIT_LIMITS.projectBytes)throw Error('ORBIT_QUOTA_EXCEEDED');
   const orbitBytes=[...this.projects.values()].reduce((sum,item)=>sum+item.stats.bytes,0);
   if(this.store.usedBytes+orbitBytes+size-oldSize>this.store.quotaBytes)throw Error('ORBIT_QUOTA_EXCEEDED');
   const now=this.store.now(),record={version:1,id:args.id,projectId:project.id,wallet:session.address,collection:args.collection,ciphertext:args.ciphertext,iv:args.iv,createdAt:previous?.createdAt||now,updatedAt:now};
   await fs.mkdir(path.dirname(file),{recursive:true,mode:0o700});
   await atomic(file,JSON.stringify(record)+'\n');
   user.records+=isNewRecord?1:0;user.bytes+=size-oldSize;user.lastActivityAt=now;await this.writeUser(project.id,user);
   const next={...current,updatedAt:now,stats:{...current.stats,users:current.stats.users+(userExists?0:1),records:current.stats.records+(isNewRecord?1:0),bytes:current.stats.bytes+size-oldSize,lastActivityAt:now},collections:{...current.collections,[args.collection]:{records:(current.collections[args.collection]?.records||0)+(isNewRecord?1:0),bytes:(current.collections[args.collection]?.bytes||0)+size-oldSize,lastActivityAt:now}}};
   await this.writeProject(next);
   return {id:args.id,collection:args.collection,updatedAt:now,sizeBytes:size};
  });
 }
 async get(args){
  const {session}=this.session(args.token);
  if(!isOrbitCollection(args.collection)||!isOrbitRecordId(args.id))throw Error('ORBIT_RECORD_INVALID');
  try{
   const record=JSON.parse(await fs.readFile(this.recordFile(session.projectId,hash(session.address),args.collection,args.id),'utf8'));
   if(record.wallet!==session.address||record.collection!==args.collection||record.id!==args.id)throw Error('ORBIT_RECORD_INVALID');
   return {record:{id:record.id,collection:record.collection,ciphertext:record.ciphertext,iv:record.iv,createdAt:record.createdAt,updatedAt:record.updatedAt}};
  }catch(error){if(error.code==='ENOENT')throw Error('ORBIT_RECORD_NOT_FOUND');throw error;}
 }
 async list(args){
  const {session,project}=this.session(args.token);
  if(!isOrbitCollection(args.collection))throw Error('ORBIT_RECORD_INVALID');
  const directory=path.join(this.directory(project.id),'records',hash(session.address),args.collection);
  let files;try{files=await fs.readdir(directory);}catch(error){if(error.code==='ENOENT')return {records:[],next:null};throw error;}
  const limit=Math.min(Math.max(Number(args.limit)||50,1),ORBIT_LIMITS.page),cursor=Math.max(0,Number(args.cursor)||0);
  const records=[];
  for(const name of files){if(!name.endsWith('.json'))continue;const record=JSON.parse(await fs.readFile(path.join(directory,name),'utf8'));if(record.wallet!==session.address||record.collection!==args.collection)continue;records.push({id:record.id,collection:record.collection,ciphertext:record.ciphertext,iv:record.iv,createdAt:record.createdAt,updatedAt:record.updatedAt});}
  records.sort((a,b)=>b.updatedAt-a.updatedAt||String(a.id).localeCompare(String(b.id)));
  const page=records.slice(cursor,cursor+limit);
  return {records:page,next:cursor+page.length<records.length?cursor+page.length:null};
 }
 async remove(args){
  const {session,project}=this.session(args.token);
  if(!isOrbitCollection(args.collection)||!isOrbitRecordId(args.id))throw Error('ORBIT_RECORD_INVALID');
  return this.serialized(async()=>{
   const current=this.requireProject(project.id),walletHash=hash(session.address),file=this.recordFile(project.id,walletHash,args.collection,args.id);
   let record;try{record=JSON.parse(await fs.readFile(file,'utf8'));}catch(error){if(error.code==='ENOENT')throw Error('ORBIT_RECORD_NOT_FOUND');throw error;}
   if(record.wallet!==session.address||record.collection!==args.collection||record.id!==args.id)throw Error('ORBIT_RECORD_NOT_FOUND');
   const size=Buffer.from(record.ciphertext,'base64').length,now=this.store.now();
   await fs.rm(file);
   const {user}=await this.readUser(project.id,session.address);user.records=Math.max(0,user.records-1);user.bytes=Math.max(0,user.bytes-size);user.lastActivityAt=now;await this.writeUser(project.id,user);
   const collection=current.collections[args.collection]||{records:0,bytes:0,lastActivityAt:now};
   const next={...current,updatedAt:now,stats:{...current.stats,records:Math.max(0,current.stats.records-1),bytes:Math.max(0,current.stats.bytes-size),lastActivityAt:now},collections:{...current.collections,[args.collection]:{records:Math.max(0,collection.records-1),bytes:Math.max(0,collection.bytes-size),lastActivityAt:now}}};
   await this.writeProject(next);
   return {removed:true,id:args.id,collection:args.collection};
  });
 }
 async handle(operation,args,ctx={}){
  if(!operation.startsWith('orbit'))throw Error('UNKNOWN_PEER_OPERATION');
  if(operation==='orbitInfo')return {version:ORBIT_VERSION,protocol:ORBIT_PROTOCOL,network:this.store.network,nodeId:this.store.nodeId,pricing:{...ORBIT_PLAN},limits:{...ORBIT_LIMITS}};
  if(operation==='orbitProjectList')return this.listProjects(ctx);
  if(operation==='orbitProjectCreate')return this.createProject(args,ctx);
  if(operation==='orbitProjectStats')return this.projectStats(args,ctx);
  if(operation==='orbitProjectDelete')return this.deleteProject(args,ctx);
  if(operation==='orbitLicenseActivate')return this.activateLicense(args,ctx);
  if(operation==='orbitActivatePayment')return this.activatePayment(args,ctx);
  if(operation==='orbitChallenge')return this.challenge(args,ctx);
  if(operation==='orbitAuth')return this.auth(args,ctx);
  if(operation==='orbitPut')return this.put(args);
  if(operation==='orbitGet')return this.get(args);
  if(operation==='orbitList')return this.list(args);
  if(operation==='orbitRemove')return this.remove(args);
  throw Error('UNKNOWN_PEER_OPERATION');
 }
}
