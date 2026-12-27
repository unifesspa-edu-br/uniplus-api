namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

/// <summary>
/// Uma posição da lista de assinantes da fase, como valeu quando o documento do resultado foi pedido: quem assina, com a conta e o nome
/// daquele momento, ou por que a pessoa ficou de fora, sem dizer quem é. Nunca é alterada.
/// </summary>
public sealed class AssinanteDoResultado : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid DocumentoDoResultadoId { get; private init; }

    /// <summary>A posição na lista da fase, a partir de 1.</summary>
    public int Posicao { get; private init; }

    /// <summary>Nulo quando a pessoa ficou de fora.</summary>
    public string? CodigoDaConta { get; private init; }

    /// <summary>Nulo quando a pessoa ficou de fora.</summary>
    public string? Nome { get; private init; }

    /// <summary>Preenchida só quando a pessoa ficou de fora do documento.</summary>
    public CausaDoAssinantePulado? Causa { get; private init; }

    // Construtor de materialização do EF Core.
    private AssinanteDoResultado()
    {
    }

    /// <remarks>Quem registra é <see cref="DocumentoDoResultado.Pedir"/>, com a lista inteira.</remarks>
    public static AssinanteDoResultado Registrar(DocumentoDoResultado documento, PosicaoDoAssinante posicao)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(posicao);
        return posicao switch
        {
            AssinanteApto apto => new() { DocumentoDoResultadoId = documento.Id, Posicao = apto.Posicao, CodigoDaConta = apto.Codigo, Nome = apto.Nome },
            AssinantePulado pulado => new() { DocumentoDoResultadoId = documento.Id, Posicao = pulado.Posicao, Causa = pulado.Causa },
            _ => throw new ArgumentOutOfRangeException(nameof(posicao), posicao.GetType().Name, "Posição de assinante desconhecida."),
        };
    }

    /// <summary>A posição como valeu no pedido do documento.</summary>
    internal PosicaoDoAssinante NaEmissao() => (PosicaoDoAssinante?)Apto()
        ?? new AssinantePulado(Posicao, Causa ?? throw new InvalidOperationException("A posição sem assinante está sem a causa."));

    /// <summary>A pessoa que assina, ou nulo quando ela ficou de fora do documento.</summary>
    internal AssinanteApto? Apto() => CodigoDaConta is { } codigo && Nome is { } nome ? new(Posicao, codigo, nome) : null;
}
