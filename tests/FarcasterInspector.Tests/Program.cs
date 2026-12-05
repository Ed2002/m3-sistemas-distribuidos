using System.Numerics;
using FarcasterInspector.Abi;
using FarcasterInspector.Chain;
using FarcasterInspector.Commands;
using FarcasterInspector.Crypto;
using FarcasterInspector.Metrics;

// Mini-framework de testes (xUnit indisponível offline): cada Check roda, registra e o processo sai com código != 0 se algo falhar.
int passed = 0, failed = 0;
void Check(string name, Func<bool> test)
{
    bool ok; string extra = "";
    try { ok = test(); } catch (Exception e) { ok = false; extra = " [exceção: " + e.Message + "]"; }
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}{extra}");
    if (ok) passed++; else failed++;
}
byte[] H(string s) => Hex.ToBytes(s);

// ---- Keccak-256 ----
Check("keccak256(\"\") = c5d246...a470", () => Keccak256.HashHex("") == "c5d2460186f7233c927e7db2dcc703c0e500b653ca82273b7bfad8045d85a470");
Check("keccak256(\"abc\") = 4e0384...6c45", () => Keccak256.HashHex("abc") == "4e03657aea45a94fc7d47ba826c8d667c0d1e6e33a64a036ec44f58fa12d6c45");
Check("keccak256 de entrada > 1 bloco (200 x 'a') difere e tem 32 bytes", () => Keccak256.Hash(new string('a', 200)).Length == 32 && Keccak256.HashHex(new string('a', 200)) != Keccak256.HashHex(new string('a', 136)));
Check("Keccak != SHA3-256 (sha3-256 vazio = a7ffc6f8...)", () => Keccak256.HashHex("") != "a7ffc6f8bf1ed76651c14756a061d662f580ff4de43b49fa82d80a4b80f8434a");

// ---- Selectors / topics ----
Check("selector owner() = 8da5cb5b", () => Keccak256.Selector("owner()") == "8da5cb5b");
Check("selector transfer(address,uint256) = a9059cbb (ERC-20)", () => Keccak256.Selector("transfer(address,uint256)") == "a9059cbb");
Check("selector pendingOwner() = e30c3978", () => Keccak256.Selector("pendingOwner()") == "e30c3978");
Check("selector paused() = 5c975abb", () => Keccak256.Selector("paused()") == "5c975abb");
Check("topic0 Transfer(address,address,uint256) = ddf252ad...", () => Keccak256.HashHex("Transfer(address,address,uint256)") == "ddf252ad1be2c89b69c2b068fc378daa952ba7f163c4a11628f55a4df523b3ef");
Check("AbiSig.Parse gera assinatura canônica do evento Add", () =>
    AbiSig.Parse("event Add(uint256 indexed fid, uint32 indexed keyType, bytes indexed key, bytes keyBytes, uint8 metadataType, bytes metadata)").Canonical == "Add(uint256,uint32,bytes,bytes,uint8,bytes)");
Check("EIP-55 checksum de exemplo conhecido", () => Hex.Checksum("0x5aaeb6053f3e94c9b9a09f33669435e7ef1beaed") == "0x5aAeb6053F3E94C9b9A09f33669435E7Ef1BeAed");

// ---- decodificação de log: Register ----
Check("decodifica log Register(to,id,recovery)", () =>
{
    var ev = KnownContracts.FindEvent("0x" + Keccak256.HashHex("Register(address,uint256,address)"), 3)!;
    var topics = new List<string> { "0x" + Keccak256.HashHex("Register(address,uint256,address)"), "0x" + Hex.AddrWord("0x1111111111111111111111111111111111111111"), "0x" + Hex.UintWord(42) };
    var d = ev.DecodeLog(topics, "0x" + Hex.AddrWord("0x2222222222222222222222222222222222222222"));
    return d[1].Value == "42" && d[2].Value.ToLower() == "0x2222222222222222222222222222222222222222";
});
// ---- decodificação de log: Add com bytes dinâmicos ----
Check("decodifica log Add (bytes dinâmicos keyBytes/metadata)", () =>
{
    var ev = KnownContracts.Events.First(e => e.Name == "Add");
    var key = new string('a', 64); // 32 bytes
    // data: offset(keyBytes)=0x60, metadataType=1, offset(metadata)=0xa0, len=32,key, len=0
    var data = "0x" + Hex.UintWord(0x60) + Hex.UintWord(1) + Hex.UintWord(0xa0) + Hex.UintWord(32) + key + Hex.UintWord(0);
    var t = new List<string> { ev.Hex, "0x" + Hex.UintWord(7), "0x" + Hex.UintWord(1), "0x" + new string('b', 64) };
    var d = ev.DecodeLog(t, data);
    return d[0].Value == "7" && d[1].Value == "1" && d[3].Value.StartsWith("0x" + key) && d[4].Value == "1" && d[5].Value == "0x";
});

// ---- Ed25519 (RFC 8032) ----
foreach (var v in VerifyCommand.Rfc8032)
{
    var vv = v;
    Check($"Ed25519 verify válida: {vv.Name}", () => Ed25519.Verify(H(vv.Pub), H(vv.Msg), H(vv.Sig)));
    Check($"Ed25519 deriva a chave pública da seed: {vv.Name}", () => Convert.ToHexString(Ed25519.DerivePublicKey(H(vv.Seed))).ToLower() == vv.Pub);
    Check($"Ed25519 sign reproduz a assinatura da RFC: {vv.Name}", () => Convert.ToHexString(Ed25519.Sign(H(vv.Seed), H(vv.Msg))).ToLower() == vv.Sig);
    Check($"Ed25519 rejeita assinatura adulterada (bit em R): {vv.Name}", () => { var s = H(vv.Sig); s[3] ^= 0x01; return !Ed25519.Verify(H(vv.Pub), H(vv.Msg), s); });
    Check($"Ed25519 rejeita assinatura adulterada (bit em S): {vv.Name}", () => { var s = H(vv.Sig); s[40] ^= 0x01; return !Ed25519.Verify(H(vv.Pub), H(vv.Msg), s); });
    Check($"Ed25519 rejeita mensagem adulterada: {vv.Name}", () => !Ed25519.Verify(H(vv.Pub), H(vv.Msg + "00"), H(vv.Sig)));
}
Check("Ed25519 rejeita chave pública errada", () => !Ed25519.Verify(H(VerifyCommand.Rfc8032[1].Pub), H(VerifyCommand.Rfc8032[0].Msg), H(VerifyCommand.Rfc8032[0].Sig)));
Check("Ed25519 rejeita tamanhos inválidos", () => !Ed25519.Verify(new byte[31], Array.Empty<byte>(), new byte[64]) && !Ed25519.Verify(new byte[32], Array.Empty<byte>(), new byte[63]));
Check("Ed25519 rejeita S >= L (maleabilidade)", () =>
{
    var s = H(VerifyCommand.Rfc8032[0].Sig);
    // S' = S + L  (mesma classe módulo L, mas não canônico)
    var L = BigInteger.Pow(2, 252) + BigInteger.Parse("27742317777372353535851937790883648493");
    var sBig = new BigInteger(s.AsSpan(32), isUnsigned: true) + L;
    var sb = sBig.ToByteArray(isUnsigned: true); if (sb.Length > 32) return true; // não cabe: já seria rejeitada
    Array.Copy(sb, 0, s, 32, sb.Length);
    return !Ed25519.Verify(H(VerifyCommand.Rfc8032[0].Pub), H(VerifyCommand.Rfc8032[0].Msg), s);
});
Check("Ed25519 sign/verify round-trip com seed arbitrária (hash de 20 bytes)", () =>
{
    var seed = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    var hash20 = Enumerable.Range(100, 20).Select(i => (byte)i).ToArray();
    var pub = Ed25519.DerivePublicKey(seed); var sig = Ed25519.Sign(seed, hash20);
    hash20[0] ^= 1;
    return Ed25519.Verify(pub, Enumerable.Range(100, 20).Select(i => (byte)i).ToArray(), sig) && !Ed25519.Verify(pub, hash20, sig);
});

// ---- Nakamoto / f / HHI ----
Weighted[] Eq(int n) => Enumerable.Range(1, n).Select(i => new Weighted($"op{i}", 1)).ToArray();
Check("f máx: n=1->0, 2->0, 3->0, 4->1, 6->1, 7->2, 10->3, 100->33", () =>
    new[] { 1, 2, 3, 4, 6, 7, 10, 100 }.Select(Decentralization.MaxFaulty).SequenceEqual(new[] { 0, 0, 0, 1, 1, 2, 3, 33 }));
Check("MinNodesFor(f)=3f+1", () => Decentralization.MinNodesFor(1) == 4 && Decentralization.MinNodesFor(33) == 100);
Check("Nakamoto: 1 operador (100%) = 1 em todos os limiares", () => { var r = Decentralization.Nakamoto(new[] { new Weighted("A", 2) }); return r.GtOneThird == 1 && r.GeOneThird == 1 && r.GtTwoThirds == 1; });
Check("Nakamoto: 2 validadores do mesmo operador = 1 operador", () => Decentralization.Nakamoto(new[] { new Weighted("N", 1), new Weighted("N", 1) }).GtOneThird == 1);
Check("Nakamoto: 4 iguais -> >1/3 = 2; >2/3 = 3", () => { var r = Decentralization.Nakamoto(Eq(4)); return r.GtOneThird == 2 && r.GeOneThird == 2 && r.GtTwoThirds == 3; });
Check("Nakamoto: 3 iguais -> >1/3 = 2, mas >=1/3 = 1 (limiar exato 1/3)", () => { var r = Decentralization.Nakamoto(Eq(3)); return r.GtOneThird == 2 && r.GeOneThird == 1; });
Check("Nakamoto: 7 iguais -> >1/3 = 3; >1/2 = 4; >2/3 = 5", () => { var r = Decentralization.Nakamoto(Eq(7)); return r.GtOneThird == 3 && r.GtHalf == 4 && r.GtTwoThirds == 5; });
Check("Nakamoto: pesos 90/6/4 -> >1/3 = 1, >1/2 = 1", () => { var r = Decentralization.Nakamoto(new[] { new Weighted("A", 90), new Weighted("B", 6), new Weighted("C", 4) }); return r.GtOneThird == 1 && r.GtHalf == 1; });
Check("HHI: 100% = 10000", () => Decentralization.Hhi(new[] { new Weighted("A", 100) }) == 10000m);
Check("HHI: 90/10 = 8200", () => Decentralization.Hhi(new[] { new Weighted("A", 90), new Weighted("B", 10) }) == 8200m);
Check("HHI: 4 iguais = 2500; 10 iguais = 1000", () => Decentralization.Hhi(Eq(4)) == 2500m && Decentralization.Hhi(Eq(10)) == 1000m);
Check("HHI normaliza participações que não somam 100", () => Decentralization.Hhi(new[] { new Weighted("A", 1), new Weighted("B", 1) }) == 5000m);

// ---- fixtures + comandos ----
Check("metrics: fixture farcaster.json -> n=7, 3 operadores, f=2, Nakamoto 1 (Neynar 5/7), sem HHI", () =>
{
    var r = MetricsCommand.Analyze("farcaster.json");
    return r.Validators == 7 && r.Operators == 3 && r.F == 2 && r.Nak.GtOneThird == 1 && r.Hhi is null;
});
Check("metrics: hipotético 4 -> f=1, Nakamoto 2; hipotético 7 -> f=2, Nakamoto 3", () =>
{
    var a = MetricsCommand.Analyze("hipotetico-4-operadores.json"); var b = MetricsCommand.Analyze("hipotetico-7-operadores.json");
    return a.F == 1 && a.Nak.GtOneThird == 2 && b.F == 2 && b.Nak.GtOneThird == 3 && a.Illustrative && b.Illustrative;
});
Check("offline: contracts lê estados dos fixtures (5 contratos, owner presente)", () =>
{
    var rpc = new FixtureRpc(Fixtures.Load("contracts.example.json"), Fixtures.Load("tx-register.example.json"));
    var st = ContractsCommand.ReadAsync(rpc).GetAwaiter().GetResult();
    return st.Count == 5 && st.All(s => s.Owner is not null) && st[4].SafeThreshold == 2 && st[4].SafeOwners == 3 && st[4].PendingOwner is not null;
});

Check("HttpRpc com URL inválida lança exceção tratável (Main devolve 3)", () =>
{
    try { new HttpRpc("foo").CallAsync("eth_chainId").GetAwaiter().GetResult(); return false; }
    catch (Exception e) { return e is InvalidOperationException or NotSupportedException or HttpRequestException or ArgumentException or UriFormatException; }
});

Console.WriteLine($"\n{passed} passaram, {failed} falharam.");
return failed == 0 ? 0 : 1;
