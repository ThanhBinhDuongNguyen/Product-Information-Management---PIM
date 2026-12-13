import assert from 'node:assert/strict';
import test from 'node:test';
import { minorAmount } from '../src/utils/money.ts';

test('PIM Int64 money round-trips as strings without Number coercion', () => {
  for (const amount of ['0', '9007199254740993', '9223372036854775807']) assert.equal(JSON.parse(JSON.stringify({ amount: minorAmount(amount) })).amount, amount);
  for (const value of [null, undefined, '', ' ']) assert.equal(minorAmount(value), null);
  assert.equal(minorAmount(0), '0'); assert.equal(minorAmount(' 0012 '), '12');
  for (const value of [-1, 1.5, NaN, Infinity, 9007199254740992, '9223372036854775808', '1e3', '-1', {}, true]) assert.throws(() => minorAmount(value));
});
