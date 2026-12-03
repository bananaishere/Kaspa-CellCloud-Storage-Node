import test from 'node:test';
import assert from 'node:assert/strict';
import {sdk as k} from '../lab/kaspa/payment.mjs';
import {paymentEngine} from '../protocol/payment-engine.js';
import {NETWORKS} from '../protocol/network.js';

const key=new k.PrivateKey('04'.repeat(32)),address=key.toPublicKey().toAddress('testnet').toString(),publicKey=key.toPublicKey().toString().slice(-64);
const engine=paymentEngine(k),projectId='ab'.repeat(16),treasury=NETWORKS['testnet-10'].treasury;
const utxo=()=>({outpoint:{transactionId:'11'.repeat(32),index:0},amount:'30000000000',scriptPublicKey:k.payToAddressScript(new k.Address(address)).toJSON(),blockDaaScore:'10',isCoinbase:false});

test('Orbit payment builder sends exactly 250 tKAS to the treasury with the project binding',()=>{
 const plan=engine.prepareOrbitPayment({networkId:'testnet-10',address,treasuryAddress:treasury,projectId,utxos:[utxo()],virtualDaaScore:100,feeRate:1});
 assert.equal(plan.mode,'ORBIT_TESTNET_DRAFT');assert.equal(plan.totalSompi,'25000000000');assert.equal(plan.projectId,projectId);
 const tx=JSON.parse(plan.unsignedJson);
 assert.equal(tx.outputs.length,2);assert.equal(BigInt(tx.outputs[0].value),25000000000n);
 assert.equal(tx.outputs[0].scriptPublicKey,'0000'+k.payToAddressScript(new k.Address(treasury)).toJSON().script);
 assert.equal(tx.payload,[...new TextEncoder().encode('cellcloud-orbit-licence:'+projectId)].map(n=>n.toString(16).padStart(2,'0')).join(''));
 const expected={projectId,address,treasuryAddress:treasury,totalSompi:'25000000000'};
 assert.equal(engine.verifyOrbitReview(plan,expected).totalSompi,'25000000000');
 const unsigned=k.Transaction.deserializeFromSafeJSON(plan.unsignedJson),signed=k.signTransaction(unsigned,[key],true),signedJson=signed.serializeToSafeJSON();
 unsigned.free();signed.free();
 const validated=engine.validateOrbitPayment(plan,signedJson,expected);
 assert.equal(validated.cryptographicSignaturesVerified,true);
});

test('Orbit payment rejects a changed treasury, amount or project payload',()=>{
 const plan=engine.prepareOrbitPayment({networkId:'testnet-10',address,treasuryAddress:treasury,projectId,utxos:[utxo()],virtualDaaScore:100,feeRate:1});
 const expected={projectId,address,treasuryAddress:treasury,totalSompi:'25000000000'};
 for(const change of [
  {...plan,totalSompi:'24900000000'},
  {...plan,treasuryAddress:'kaspatest:qqdcf32k0vfxgsyet5ldt246q4jaw8scx3sysx0lnstlt6w4m5rc7tsx6em34'},
  {...plan,projectId:'cd'.repeat(16)}
 ])assert.throws(()=>engine.verifyOrbitReview(change,expected),/ORBIT|INVALID/);
 const tx=JSON.parse(plan.unsignedJson);tx.outputs[0].value='24900000000';const changed={...plan,unsignedJson:JSON.stringify(tx),unsignedSha256:undefined};
 assert.throws(()=>engine.verifyOrbitReview(changed,expected),/PLAN_CHANGED/);
});
