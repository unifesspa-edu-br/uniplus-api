namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Security.Cryptography;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que identifica um código pedido: a convocação, o número do pedido nela e o endereço que o recebe.</summary>
public sealed record PedidoDeCodigoDoEmail(Guid InscricaoId, Guid ConvocacaoId, int Numero, string Endereco, Guid PedidoDeEmailId);

/// <summary>Até quando e quantas vezes o código pode ser digitado. Cada código guarda os valores do momento da emissão.</summary>
public sealed record ValidadeDoCodigoDoEmail(DateTimeOffset EnviadoEm, TimeSpan Duracao, int Tentativas);

/// <summary>
/// Um código enviado para confirmar o endereço do Gmail da entrevista por videoconferência numa convocação
/// (UNI-REQ-0667). A confirmação vale para a convocação e o endereço; só o último código pedido pode ser digitado.
/// Do código se guarda o resumo com chave, apagado no acerto, no fim das tentativas, no pedido seguinte ou depois
/// do vencimento.
/// </summary>
public sealed class ConfirmacaoDoEmailDaBanca : EntityBase
{
    private ConfirmacaoDoEmailDaBanca() { }

    public Guid InscricaoId { get; private set; }
    public Guid ConvocacaoId { get; private set; }
    public int Numero { get; private set; }
    public string Endereco { get; private set; } = string.Empty;
    public byte[]? CodigoResumo { get; private set; }
    public Guid PedidoDeEmailId { get; private set; }
    public DateTimeOffset EnviadoEm { get; private set; }
    public DateTimeOffset VenceEm { get; private set; }
    public int TentativasRestantes { get; private set; }
    public DateTimeOffset? ConfirmadoEm { get; private set; }

    public static ConfirmacaoDoEmailDaBanca Pedir(Guid id, PedidoDeCodigoDoEmail pedido, byte[] codigoResumo, ValidadeDoCodigoDoEmail validade)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(codigoResumo);
        ArgumentNullException.ThrowIfNull(validade);
        ArgumentException.ThrowIfNullOrWhiteSpace(pedido.Endereco, nameof(pedido));
        return Criar(id, pedido, codigoResumo, validade);
    }

    private static ConfirmacaoDoEmailDaBanca Criar(
        Guid id, PedidoDeCodigoDoEmail pedido, byte[] codigoResumo, ValidadeDoCodigoDoEmail validade) =>
        new()
        {
            Id = id,
            InscricaoId = pedido.InscricaoId,
            ConvocacaoId = pedido.ConvocacaoId,
            Numero = pedido.Numero,
            Endereco = pedido.Endereco.Trim(),
            PedidoDeEmailId = pedido.PedidoDeEmailId,
            CodigoResumo = codigoResumo,
            EnviadoEm = validade.EnviadoEm,
            VenceEm = validade.EnviadoEm + validade.Duracao,
            TentativasRestantes = validade.Tentativas,
        };

    /// <summary>Um pedido mais novo tomou o lugar deste: só o último se digita, e o resumo deste deixa de servir.</summary>
    public void Substituir() => CodigoResumo = null;

    /// <summary>Os endereços se comparam sem diferença entre maiúsculas e minúsculas e sem espaços nas pontas.</summary>
    public bool EhDoEndereco(string endereco)
    {
        ArgumentNullException.ThrowIfNull(endereco);
        return string.Equals(Endereco, endereco.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Confere o código digitado; o erro gasta uma tentativa, e o que já foi confirmado continua confirmado.</summary>
    public SituacaoDoCodigoDigitado Conferir(byte[] resumoDigitado, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(resumoDigitado);
        if (ConfirmadoEm is not null) return SituacaoDoCodigoDigitado.Confirmado;
        if (SemTentativaPossivel(agora) is { } impedimento) return impedimento;
        return CryptographicOperations.FixedTimeEquals(CodigoResumo!, resumoDigitado) ? Confirmar(agora) : GastarTentativa();
    }

    /// <summary>Por que o código ainda não confirmado já não aceita tentativa; nulo enquanto aceita.</summary>
    public SituacaoDoCodigoDigitado? SemTentativaPossivel(DateTimeOffset agora)
    {
        if (ConfirmadoEm is not null) return null;
        if (agora >= VenceEm) return SituacaoDoCodigoDigitado.Vencido;
        return CodigoResumo is null ? SituacaoDoCodigoDigitado.TentativasEsgotadas : null;
    }

    private SituacaoDoCodigoDigitado Confirmar(DateTimeOffset agora)
    {
        ConfirmadoEm = agora;
        CodigoResumo = null;
        return SituacaoDoCodigoDigitado.Confirmado;
    }

    private SituacaoDoCodigoDigitado GastarTentativa()
    {
        TentativasRestantes--;
        if (TentativasRestantes > 0) return SituacaoDoCodigoDigitado.Incorreto;
        CodigoResumo = null;
        return SituacaoDoCodigoDigitado.TentativasEsgotadas;
    }
}
