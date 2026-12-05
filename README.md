# FarcasterInspector

Ferramenta de linha de comando (.NET 8, **somente a BCL**, sem pacotes NuGet) criada como **ferramenta de evidência**
para o Trabalho 3 (M3) de Sistemas Distribuídos, Tema 10 (Farcaster), ênfase B (governança e descentralização real).
Ela apoia as demonstrações **D2** (transação de registro real), **D4** (concentração/cliente dominante) e a questão **S3**
(critérios objetivos de descentralização). Foi gerada com apoio de IA generativa (Claude) e **deve ser conferida pela equipe**
(ver "Limitações").

## O que ela faz

| Comando | O que faz | Precisa de rede? |
|---|---|---|
| `contracts` | Via JSON-RPC (`eth_call`) na OP Mainnet lê `owner()`, `pendingOwner()` e `paused()` de IdRegistry, IdGateway, KeyRegistry, KeyGateway e StorageRegistry; checa se o owner é EOA ou contrato (`eth_getCode`) e sonda se é um Gnosis Safe (`getThreshold()`/`getOwners()`); imprime tabela e interpretação de **quem controla**. | sim (ou `--offline`) |
| `tx <hash>` | `eth_getTransactionByHash` + `eth_getTransactionReceipt`; decodifica hash, bloco, `from`, `to` (com nome do contrato conhecido), selector e nome do método com argumentos, `value`, `gasUsed`, `effectiveGasPrice`, `l1Fee` (OP Stack) e os **logs**, identificando cada evento pelo Keccak-256 da assinatura (`topic0`). | sim (ou `--offline`) |
| `verify --pubkey H --hash H --sig H` | Verifica assinatura **Ed25519 (RFC 8032)** implementada com `BigInteger` + `SHA512`. `verify --selftest` roda os vetores da RFC. | não |
| `metrics a.json [b.json ...]` | Coeficiente de Nakamoto (limiares > 1/3, >= 1/3, > 1/2, > 2/3), f máximo tolerado (`floor((n-1)/3)`), HHI de participação de clientes. Aceita vários arquivos e imprime tabela comparativa. | não |
| `keccak <texto>` / `selector <assinatura>` | Utilitários (ex.: `selector "owner()"` -> `0x8da5cb5b`). | não |

Opções globais: `--offline` (usa `fixtures/`, **dados de exemplo, não reais**), `--rpc <url>` e a variável de ambiente
`OP_RPC_URL` (padrão `https://mainnet.optimism.io`).

## Como rodar

Com Docker (imagens `mcr.microsoft.com/dotnet/sdk:8.0` e `runtime:8.0`):

```bash
docker compose build
docker compose run --rm inspector contracts
docker compose run --rm inspector tx 0x<hash-de-uma-transacao-register>
docker compose run --rm inspector metrics fixtures/farcaster.json
docker compose run --rm inspector verify --selftest
docker compose run --rm inspector --offline contracts      # sem rede, fixtures de exemplo
OP_RPC_URL=https://seu-provedor docker compose run --rm inspector contracts
docker compose --profile tests run --rm tests               # testes
```

Sem Docker (SDK .NET 8):

```bash
dotnet build
dotnet run --project src/FarcasterInspector -- contracts
dotnet run --project src/FarcasterInspector -- tx 0x<hash>
dotnet run --project src/FarcasterInspector -- metrics fixtures/farcaster.json fixtures/hipotetico-4-operadores.json fixtures/hipotetico-7-operadores.json
dotnet run --project src/FarcasterInspector -- verify --pubkey <hex32> --hash <hex> --sig <hex64>
dotnet run --project src/FarcasterInspector -- --offline contracts
dotnet run --project tests/FarcasterInspector.Tests           # sai com código != 0 se algum teste falhar
```

No PowerShell (Windows): `$env:OP_RPC_URL="https://seu-provedor"; dotnet run --project src/FarcasterInspector -- contracts`.
Se o RPC devolver erro no corpo (ex.: rate limit), o programa imprime `AVISO RPC` com `code`/`message` no stderr: nesse caso os campos "n/d" não são fato; troque `OP_RPC_URL` e repita.

Códigos de saída: 0 ok; 1 assinatura inválida/teste falhou; 2 dado não encontrado/erro de entrada; 3 falha de rede; 64 uso incorreto.

### Roteiro sugerido para a demonstração D2/D4 (rodando ao vivo na máquina da equipe)

1. `contracts` — anotar os owners reais e o tipo (EOA/Safe). **Esses valores devem ser conferidos no explorador** (optimistic.etherscan.io) e a entidade por trás do endereço identificada com fonte externa.
2. Escolher uma transação **direta** em `IdGateway.register(address)` (o Bundler não é decodificado; via Bundler o método aparece como desconhecido). Escolher uma transação `register` no IdGateway no explorador, copiar o hash e rodar `tx 0x...` (o evento `Register` aparece emitido pelo IdRegistry).
3. `metrics fixtures/farcaster.json` — **antes**, editar o JSON com os números que a equipe conseguir confirmar.

## Saída de exemplo (modo `--offline`: DADOS FABRICADOS)

> Os endereços de owner abaixo (`0x3333...`, `0x4444...`) foram **inventados** nas fixtures para exercitar o código.
> **Não são os owners reais** e não devem ser citados como fato. Rode sem `--offline` para ler a cadeia.

`contracts --offline`:

```text
*** MODO OFFLINE: dados de EXEMPLO (fixtures), NÃO são dados reais da blockchain ***

Fonte dos dados: OFFLINE (fixtures de exemplo — dados NÃO reais)

Contrato        | Endereço                                   | owner()                                    | pendingOwner()                             | paused() | Tipo do owner
----------------+--------------------------------------------+--------------------------------------------+--------------------------------------------+----------+------------------
IdRegistry      | 0x00000000Fc6c5F01Fc30151999387Bb99A9f489b | 0x3333333333333333333333333333333333333333 | -                                          | não      | EOA (chave única)
IdGateway       | 0x00000000Fc25870C6eD6b6c7E41Fb078b7656f69 | 0x3333333333333333333333333333333333333333 | -                                          | não      | EOA (chave única)
KeyRegistry     | 0x00000000Fc1237824fb747aBDE0FF18990E59b7e | 0x3333333333333333333333333333333333333333 | -                                          | não      | EOA (chave única)
KeyGateway      | 0x00000000fC56947c7E7183f8Ca4B62398CaAdf0B | 0x3333333333333333333333333333333333333333 | -                                          | não      | EOA (chave única)
StorageRegistry | 0x00000000fcCe7f938e7aE6D3c335bD6a1a7c593D | 0x4444444444444444444444444444444444444444 | 0x5555555555555555555555555555555555555555 | não      | Safe 2-de-3

Interpretação (quem controla):
  - 2 owners distintos entre 5 contratos: 0x3333333333333333333333333333333333333333, 0x4444444444444444444444444444444444444444.
  - Owner 0x3333333333333333333333333333333333333333 de [IdRegistry, IdGateway, KeyRegistry, KeyGateway] é uma EOA: UMA chave privada controla; não há multisig nem timelock visível. Risco de chave única.
  - Owner 0x4444444444444444444444444444444444444444 de [StorageRegistry] parece um Gnosis Safe com quórum 2-de-3: controle compartilhado entre os signatários do Safe. Identifique os signatários no explorador.
  - StorageRegistry: transferência de ownership PENDENTE (Ownable2Step) para 0x5555555555555555555555555555555555555555 — ainda não aceita.
  - O owner tipicamente pode pausar e alterar parâmetros/dependências dos contratos (confira no código-fonte verificado no explorador); isso é o 'botão on-chain' da governança.
  - O endereço NÃO diz quem é o dono real: associe-o a uma entidade (Neynar, Merkle etc.) com fontes externas (rótulos do explorador, anúncios).
```

`tx 0xee... --offline` (transação **fabricada**; hash, endereços, bloco e taxas são exemplos):

```text
*** MODO OFFLINE: dados de EXEMPLO (fixtures), NÃO são dados reais da blockchain ***

Fonte dos dados: OFFLINE (fixtures de exemplo — dados NÃO reais)

== TRANSAÇÃO ==
hash        : 0xeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee
bloco       : 500000 (0x7a120)
from        : 0x1111111111111111111111111111111111111111
to          : 0x00000000Fc25870C6eD6b6c7E41Fb078b7656f69  <- IdGateway (Farcaster)
value       : 0.000000000000000000 ETH
nonce       : 3
método      : selector 0x4420e486 -> register(address)
   arg recovery       (address) = 0x2222222222222222222222222222222222222222

== RECIBO ==
status      : sucesso
gasUsed     : 181745
effGasPrice : 100000 wei (0.0001 gwei)
taxa L2     : 0.000000018174500000 ETH  (gasUsed x effectiveGasPrice)
l1Fee       : 0.000050000000000000 ETH  (custo de publicar os dados no L1 — específico do OP Stack)
taxa total  : 0.000050018174500000 ETH

== LOGS (2) ==
[0] emitido por 0x00000000Fc6c5F01Fc30151999387Bb99A9f489b  <- IdRegistry (Farcaster)
    topic0 = 0xf2e19a901b0748d8b08e428d0468896a039ac751ec4fec49b44b7b9c28097e45
    evento: Register(address,uint256,address)
      [indexed] to             (address) = 0x1111111111111111111111111111111111111111
      [indexed] id             (uint256) = 1234567
                recovery       (address) = 0x2222222222222222222222222222222222222222
[1] emitido por 0x00000000fcCe7f938e7aE6D3c335bD6a1a7c593D  <- StorageRegistry (Farcaster)
    topic0 = 0xaabd75b90fb7114eb9587a54f00ce5ebe8cb4a70627f3a6c26e506ffd771fe2f
    evento: Rent(address,uint256,uint256)
      [indexed] payer          (address) = 0x00000000Fc25870C6eD6b6c7E41Fb078b7656f69
      [indexed] fid            (uint256) = 1234567
                units          (uint256) = 1
```

`metrics fixtures/farcaster.json fixtures/hipotetico-4-operadores.json fixtures/hipotetico-7-operadores.json`
(Farcaster: lista oficial de validadores do Snapchain, https://snapchain.farcaster.xyz/validators, consultada em 25/11/2026: 7 validadores, Neynar 5, Uno 1, Degen 1. Não há dado público confiável de participação por cliente. Os cenários hipotéticos são construídos):

```text
=== Farcaster / Snapchain (lista oficial de validadores, consultada em 25/11/2026) ===
  fonte: https://snapchain.farcaster.xyz/validators - 7 validadores: Neynar 5, Uno 1, Degen 1 (consulta em 25/11/2026). Nao ha dado publico confiavel de participacao por cliente, por isso 'clients' foi omitido.
  nota : O conjunto de validadores muda com o tempo (validators.toml no repositorio farcasterxyz/snapchain). Atualize os numeros antes de citar.
  -- Consenso BFT (Tendermint/Malachite: n >= 3f+1) --
  validadores (n)                    : 7
  operadores independentes           : 3  (Neynar=5, Degen=1, Uno=1)
  f máx. tolerado (por validadores)  : 2   [floor((n-1)/3)]
  f máx. tolerado (por operadores)   : 0   [se cada operador for um ponto de falha]
  Nakamoto  > 1/3 do poder de voto   : 1   (convenção: bloquear/parar a finalização)
  Nakamoto >= 1/3 do poder de voto   : 1   (limiar exato p/ quebrar safety: safety só é garantida com < 1/3 bizantino)
  Nakamoto  > 1/2                    : 1
  Nakamoto  > 2/3 (quórum sozinho)   : 1   (finaliza blocos sem os demais)
  -- Participação de clientes --
  (sem dados de clientes)

=== HIPOTETICO: 4 operadores independentes, 1 validador cada ===
  ** DADOS ILUSTRATIVOS/HIPOTÉTICOS — não representam medições reais **
  fonte: Cenario construido para ilustrar o limite n >= 3f+1; nao e medicao de nenhuma rede.
  -- Consenso BFT (Tendermint/Malachite: n >= 3f+1) --
  validadores (n)                    : 4
  operadores independentes           : 4  (Operador A=1, Operador B=1, Operador C=1, Operador D=1)
  f máx. tolerado (por validadores)  : 1   [floor((n-1)/3)]
  f máx. tolerado (por operadores)   : 1   [se cada operador for um ponto de falha]
  Nakamoto  > 1/3 do poder de voto   : 2   (convenção: bloquear/parar a finalização)
  Nakamoto >= 1/3 do poder de voto   : 2   (limiar exato p/ quebrar safety: safety só é garantida com < 1/3 bizantino)
  Nakamoto  > 1/2                    : 3
  Nakamoto  > 2/3 (quórum sozinho)   : 3   (finaliza blocos sem os demais)
  -- Participação de clientes --
    Cliente 1                      40.0%
    Cliente 2                      30.0%
    Cliente 3                      20.0%
    Cliente 4                      10.0%
  HHI                                : 3000 / 10000  (altamente concentrado)
  cliente dominante                  : Cliente 1 (40.0%)
  (faixas de HHI usadas: <1000, <1800, <2500, >=2500 — referência de diretrizes antitruste dos EUA; limiares variam entre versões)

=== HIPOTETICO: 7 operadores independentes, 1 validador cada ===
  ** DADOS ILUSTRATIVOS/HIPOTÉTICOS — não representam medições reais **
  fonte: Cenario construido para ilustrar o limite n >= 3f+1; nao e medicao de nenhuma rede.
  -- Consenso BFT (Tendermint/Malachite: n >= 3f+1) --
  validadores (n)                    : 7
  operadores independentes           : 7  (Operador A=1, Operador B=1, Operador C=1, Operador D=1, Operador E=1, Operador F=1, Operador G=1)
  f máx. tolerado (por validadores)  : 2   [floor((n-1)/3)]
  f máx. tolerado (por operadores)   : 2   [se cada operador for um ponto de falha]
  Nakamoto  > 1/3 do poder de voto   : 3   (convenção: bloquear/parar a finalização)
  Nakamoto >= 1/3 do poder de voto   : 3   (limiar exato p/ quebrar safety: safety só é garantida com < 1/3 bizantino)
  Nakamoto  > 1/2                    : 4
  Nakamoto  > 2/3 (quórum sozinho)   : 5   (finaliza blocos sem os demais)
  -- Participação de clientes --
    Cliente 1                      25.0%
    Cliente 2                      20.0%
    Cliente 3                      15.0%
    Cliente 4                      15.0%
    Cliente 5                      10.0%
    Cliente 6                      10.0%
    Cliente 7                       5.0%
  HHI                                : 1700 / 10000  (moderadamente concentrado)
  cliente dominante                  : Cliente 1 (25.0%)
  (faixas de HHI usadas: <1000, <1800, <2500, >=2500 — referência de diretrizes antitruste dos EUA; limiares variam entre versões)

=== COMPARAÇÃO ===
cenário                                        n ops  f N>1/3 N>1/2    HHI  ilustrativo?   (n/f/N>1/3: '-' = sem consenso BFT)
Farcaster / Snapchain (lista oficial de val…   7   3  2     1     1    n/d  não
HIPOTETICO: 4 operadores independentes, 1 v…   4   4  1     2     3   3000  SIM
HIPOTETICO: 7 operadores independentes, 1 v…   7   7  2     3     4   1700  SIM
```

`verify --selftest`:

```text
VÁLIDA    RFC 8032 TEST 1 (mensagem vazia)
VÁLIDA    RFC 8032 TEST 2 (1 byte: 0x72)
INVÁLIDA  TEST 1 com 1 bit da assinatura adulterado (esperado: INVÁLIDA)
```

### Como ler o `metrics`

* **n** = nº de validadores; **f = floor((n-1)/3)** (de `n >= 3f+1`). No Farcaster hoje, n=7 e f=2 por contagem, mas um único operador (Neynar, 5 de 7) passa de 2/3 dos votos.
* **Nakamoto > 1/3**: menor nº de **operadores** (não de validadores: vários validadores do mesmo operador contam como um) cuja soma de poder de voto passa de 1/3. Em BFT, safety só é garantida com **menos** de 1/3 de poder bizantino; e a finalização para se >= 1/3 do poder ficar indisponível (precisa-se de > 2/3 de votos). Por isso o programa mostra também o limiar `>= 1/3` e `> 2/3` (operador que finaliza sozinho). Aritmética exata (decimal), sem comparação de ponto flutuante.
* **HHI** = soma dos quadrados das participações percentuais (0 a 10.000). Faixas usadas: < 1.000; < 1.800; < 2.500; >= 2.500. São faixas inspiradas em diretrizes antitruste dos EUA (os limiares variam entre versões das diretrizes); servem como régua, não como verdade absoluta.
* Fixtures de Bluesky e Nostr têm `"model": "none"` e **números inventados** ("ilustrativo"): essas redes não têm consenso global; só se calcula Nakamoto (> 1/2) sobre operadores de infraestrutura e HHI de clientes. Substitua por dados reais antes de citar.

Formato do JSON de entrada:

```json
{
  "name": "...", "illustrative": false, "model": "bft",
  "source": "de onde vêm os números", "note": "ressalvas",
  "validators": [ { "operator": "Neynar", "count": 2, "power": 1 } ],
  "clients": [ { "name": "App X", "share": 90 }, { "name": "Outros", "share": 10 } ]
}
```

## Arquitetura do código

```text
src/FarcasterInspector/
  Program.cs                    # parsing de argumentos globais e despacho de comandos
  Crypto/Keccak256.cs           # Keccak-256 (padding 0x01 do Ethereum; NÃO é SHA3-256), selector de 4 bytes
  Crypto/Ed25519.cs             # Ed25519 RFC 8032: verify (e sign/derive só para testes), BigInteger + SHA512
  Abi/Hex.cs, Abi/AbiSig.cs     # hex, checksum EIP-55, parser de assinaturas "event X(address indexed a, ...)", decodificação de logs/calldata
  Chain/KnownContracts.cs       # endereços (conferidos em docs.farcaster.xyz), funções e eventos conhecidos; topic0/selector calculados em execução
  Chain/Rpc.cs                  # IRpc; HttpRpc (JSON-RPC 2.0 sobre HttpClient); FixtureRpc (offline)
  Commands/*.cs                 # contracts, tx, verify, metrics, carregamento de fixtures
  Metrics/Decentralization.cs   # Nakamoto, f, HHI
tests/FarcasterInspector.Tests/ # console de testes próprio (xUnit indisponível offline), 44 verificações
fixtures/                       # JSONs de exemplo (offline e métricas)
```

Decisões: (1) o modo `--offline` troca só a implementação de `IRpc`, então **o mesmo código de decodificação** é exercitado; (2) selectors e `topic0` **não são constantes copiadas**: são calculados do texto da assinatura com o Keccak-256 próprio, validado por vetores conhecidos (`keccak256("") = c5d24601...a470`, `owner()` = `8da5cb5b`, `Transfer(address,address,uint256)` = `ddf252ad...`); (3) a ferramenta nunca assina nem envia transações: só leitura.

Testes: Keccak (vazio, "abc", multibloco), selectors, EIP-55, decodificação de `Register` e `Add` (bytes dinâmicos), Ed25519 com os vetores TEST 1 e TEST 2 da RFC 8032 (verificação, derivação da chave pública, assinatura reproduzida bit a bit, e rejeição de assinatura/mensagem/chave adulterada e de `S >= L`), f, Nakamoto, HHI e fixtures.

## Relação com os conceitos da disciplina

* **U3 (comunicação indireta / RPC)**: `contracts` e `tx` são chamadas de procedimento remoto (JSON-RPC 2.0 sobre HTTP) a um nó da OP Mainnet; `eth_call` é leitura de estado sem transação (sem consenso), em contraste com enviar uma transação, que precisa ser ordenada e finalizada. O resultado depende de **confiar no nó RPC consultado** (outro ponto de centralização prático).
* **U5 (assinatura digital / contratos)**: `verify` mostra a primitiva que sustenta o Farcaster: cada mensagem é assinada com Ed25519 por uma *signer key* registrada no KeyRegistry; validadores e clientes conferem a assinatura contra a chave ativa do FID. `contracts` mostra a camada de **contratos** e quem tem poder de alterá-los (owner).
* **U7 (tolerância a falhas bizantinas)**: `metrics` implementa `n >= 3f+1` e o limiar de 1/3 do Tendermint/Malachite (Snapchain): quantos operadores independentes existem decide se a tolerância bizantina é real ou só nominal. Com todos os validadores sob um operador, a garantia BFT é vazia contra ele.

### Assinatura no Farcaster e o que o `verify` NÃO faz

No protocolo, uma mensagem contém `MessageData` (protobuf), o **hash BLAKE3 de 20 bytes** do `MessageData`, o esquema de assinatura, a **assinatura Ed25519 sobre esse hash de 20 bytes** e a chave pública do signer. Portanto, para conferir uma mensagem real:

1. serializar o `MessageData` e calcular o BLAKE3 truncado a 20 bytes (**esta ferramenta não calcula BLAKE3**: a BCL não tem; use outra ferramenta e confira com o campo `hash` da mensagem);
2. rodar `verify --pubkey <signer 32 bytes em hex> --hash <hash de 20 bytes em hex> --sig <assinatura de 64 bytes em hex>`.

Isso descreve o formato do protocolo segundo a documentação (docs.farcaster.xyz e repositório farcasterxyz/protocol). O comando `verify` confere qualquer par (mensagem de bytes arbitrários, assinatura, chave); não sabe nada de Farcaster.

## Transação real para testar ao vivo

`docker compose run --rm inspector tx 0xa222bee1f4c541ca660e19b577b6fe9f7fbc05cada8b13ed140c0e9df6d66723`

Registro do FID 3.359.326 em 24/11/2026 (bloco 159.982.472), via `IdGateway.register(address recovery)`. Conferido em 25/11/2026 no explorer.optimism.io: seletor `0x4420e486`, eventos `Register` (topic0 `0xf2e19a90…097e45`) e `Rent` (topic0 `0xaabd75b9…fe2f`), os mesmos valores que esta ferramenta calcula; taxa total 160.476.206.244 wei = 158.585.003.964 (execução L2) + 1.891.202.280 (dados no L1).

## Limitações (honestas)

* **Não foi testada ao vivo contra a OP Mainnet** pelo autor: o ambiente de desenvolvimento não tinha rede. O caminho de rede (`HttpRpc`) é simples, mas a primeira execução real é da equipe. Resultados ao vivo devem ser conferidos no explorador.
* **Endereços dos contratos e assinaturas de função/evento** foram conferidos em 25/11/2026 com https://docs.farcaster.xyz/reference/contracts/deployments (IdRegistry, KeyRegistry, StorageRegistry, IdGateway, KeyGateway; o Bundler é 0x00000000fc04c910a0b5fea33b03e0447ad0b0aa). O `topic0` só é o certo se a assinatura do evento estiver correta; um evento não reconhecido aparece como "desconhecido", sem inventar nome. Contratos podem ter sido atualizados/transferidos após janeiro de 2026.
* O `owner()` revela um **endereço**, não uma pessoa/empresa. Atribuí-lo (Neynar, Merkle, outro) exige fonte externa. A sonda de Safe só reconhece Gnosis Safe; timelocks e outros contratos aparecem como "contrato (tipo não identificado)". Se algum contrato não tiver `pendingOwner()`/`paused()`, a coluna mostra `n/d`/`-`.
* `--offline` usa **fixtures fabricadas**: servem para ensaiar e testar, não como evidência.
* O `metrics` apenas calcula sobre os números informados. Os números do Farcaster vêm da lista oficial de validadores (25/11/2026) e mudam com o tempo; Bluesky e Nostr são **ilustrativos inventados**. HHI e Nakamoto simplificam a realidade (poder de voto igual por validador por padrão; "cliente" tratado como participação de usuários, sem distinguir DAU, contas ou volume).
* **Ed25519 é didático**: coordenadas afins, não é tempo constante, usa verificação sem cofator; não use para segurança real. Validado com RFC 8032 TEST 1/TEST 2 e casos adulterados, mas não auditado.
* Não decodifica transações em lote (Bundler) nem argumentos do tipo `tuple`; não consulta Snapchain/Hubs nem calcula BLAKE3; `l1Fee` só aparece se o RPC o incluir no recibo (OP Stack).
* RPC público (`mainnet.optimism.io`) tem limite de requisições; use `OP_RPC_URL` com outro provedor se necessário.
