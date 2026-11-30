namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Como a versão publicada congelou o dado citado pela exigência de documento e como o catálogo vivo o
/// descreve hoje. O padrão é o dado que nada mudou desde a publicação.
/// </summary>
internal sealed record SituacaoDoDadoCitado
{
    /// <summary>O domínio que a versão publicada congelou para o dado.</summary>
    public TipoDoDado DominioCongelado { get; init; } = TipoDoDado.SimOuNao;

    /// <summary>O domínio que o catálogo vivo declara hoje para o dado.</summary>
    public TipoDoDado DominioNoCatalogo { get; init; } = TipoDoDado.SimOuNao;

    /// <summary>A classificação de proteção que o catálogo vivo declara hoje para o dado.</summary>
    public string ClassificacaoNoCatalogo { get; init; } = "PESSOAL";

    /// <summary>Se o registro de codecs consegue reidratar a versão publicada.</summary>
    public bool Reidratavel { get; init; } = true;

    /// <summary>A versão publicada coletou o dado como data, e o processo o coleta como booleano.</summary>
    public bool ItemPublicadoComoData { get; init; }

    /// <summary>O processo coleta, além do dado citado, um dado que nenhuma versão publicada coletou.</summary>
    public bool ComItemNovo { get; init; }

    /// <summary>O catálogo vivo reclassificou o dado do item novo como derivado, e ele deixou de ser coletável.</summary>
    public bool ItemNovoReclassificadoNoCatalogo { get; init; }

    /// <summary>A exigência cita também, no gatilho, um dado que o catálogo vivo não tem.</summary>
    public bool ExigenciaCitaDadoAusenteDoCatalogo { get; init; }

    /// <summary>O catálogo vivo reclassificou o próprio dado citado como derivado, e ele deixou de ser coletável.</summary>
    public bool DadoCitadoReclassificadoNoCatalogo { get; init; }

    public TipoDeCampo TipoDoItemPublicado => ItemPublicadoComoData ? TipoDeCampo.Data : TipoDeCampo.SimOuNao;

    public bool PublicadoDivergeDoProcesso => ItemPublicadoComoData || ComItemNovo;
}
