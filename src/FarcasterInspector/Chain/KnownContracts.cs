using FarcasterInspector.Abi;

namespace FarcasterInspector.Chain;

/// <summary>
/// Endereços e assinaturas conhecidos do protocolo Farcaster na OP Mainnet (chain id 10).
/// Conferidos em 25/11/2026 com docs.farcaster.xyz/reference/contracts/deployments — confira cada endereço e cada
/// assinatura abaixo na documentação oficial e no explorador (optimistic.etherscan.io)
/// antes de citar no trabalho. Os endereços foram informados ao autor do código como
/// "valores conhecidos do protocolo", mas esta ferramenta não os validou ao vivo.
/// </summary>
public static class KnownContracts
{
    public const long OpMainnetChainId = 10;
    public const string DefaultRpc = "https://mainnet.optimism.io";

    public static readonly (string Name, string Address)[] Contracts =
    {
        ("IdRegistry",      "0x00000000Fc6c5F01Fc30151999387Bb99A9f489b"),
        ("IdGateway",       "0x00000000Fc25870C6eD6b6c7E41Fb078b7656f69"),
        ("KeyRegistry",     "0x00000000Fc1237824fb747aBDE0FF18990E59b7e"),
        ("KeyGateway",      "0x00000000fC56947c7E7183f8Ca4B62398CaAdf0B"),
        ("StorageRegistry", "0x00000000fcCe7f938e7aE6D3c335bD6a1a7c593D"),
    };

    public static string? NameOf(string? address) =>
        address is null ? null : Contracts.FirstOrDefault(c => string.Equals(c.Address, address, StringComparison.OrdinalIgnoreCase)).Name;

    /// <summary>Funções conhecidas (assinaturas conforme a ABI publicada no explorador). O selector é calculado com nosso Keccak-256.</summary>
    public static readonly AbiSig[] Functions = new[]
    {
        "function register(address recovery)",                                   // IdGateway
        "function register(address recovery, uint256 extraStorage)",              // IdGateway
        "function registerFor(address to, address recovery, uint256 deadline, bytes sig)", // IdGateway
        "function add(uint32 keyType, bytes key, uint8 metadataType, bytes metadata)",     // KeyGateway
        "function rent(uint256 fid, uint256 units)",                              // StorageRegistry
        "function changeRecoveryAddress(address recovery)",                       // IdRegistry
        "function transferOwnership(address newOwner)",                           // Ownable2Step
        "function acceptOwnership()",
        "function pause()", "function unpause()",
        "function owner()", "function pendingOwner()", "function paused()",
    }.Select(AbiSig.Parse).ToArray();

    /// <summary>Eventos conhecidos (assinaturas conforme a ABI publicada no explorador).</summary>
    public static AbiSig? FindEvent(string topic0, int topicCount) =>
        Events.FirstOrDefault(e => e.Hex == topic0.ToLowerInvariant() && e.Params.Count(p => p.Indexed) == topicCount - 1)
        ?? Events.FirstOrDefault(e => e.Hex == topic0.ToLowerInvariant());

    public static readonly AbiSig[] Events = new[]
    {
        "event Register(address indexed to, uint256 indexed id, address recovery)",                       // IdRegistry
        "event Transfer(address indexed from, address indexed to, uint256 id)",                           // IdRegistry (sem relação com ERC-20)
        "event Transfer(address indexed from, address indexed to, uint256 value)",                        // ERC-20 (mesmo topic0; distingue-se pelo nº de topics)
        "event Transfer(address indexed from, address indexed to, uint256 indexed tokenId)",              // ERC-721
        "event Recover(address indexed from, address indexed to, uint256 indexed id)",
        "event ChangeRecoveryAddress(uint256 indexed id, address indexed recovery)",
        "event Add(uint256 indexed fid, uint32 indexed keyType, bytes indexed key, bytes keyBytes, uint8 metadataType, bytes metadata)", // KeyRegistry
        "event Remove(uint256 indexed fid, bytes indexed key, bytes keyBytes)",                           // KeyRegistry
        "event Rent(address indexed payer, uint256 indexed fid, uint256 units)",                          // StorageRegistry
        "event OwnershipTransferred(address indexed previousOwner, address indexed newOwner)",
        "event OwnershipTransferStarted(address indexed previousOwner, address indexed newOwner)",
        "event Paused(address account)", "event Unpaused(address account)",
    }.Select(AbiSig.Parse).ToArray();
}
