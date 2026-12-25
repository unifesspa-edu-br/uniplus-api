namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.ObjectModel;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>A avaliação e os dados apurados para o envio, com os documentos que integram o comprovante.</summary>
public sealed record ApuracaoDoEnvio
{
    public ApuracaoDoEnvio(ResultadoDaAvaliacaoDaInscricao avaliacao, IReadOnlyDictionary<string, JsonElement> derivados,
        IReadOnlyDictionary<string, DefinicaoDaResposta> definicoesDosDerivados, IReadOnlyList<ArquivoConfirmado> arquivosConfirmados,
        MunicipiosConferidos? municipios = null, IReadOnlyDictionary<string, DateOnly>? datas = null)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(derivados);
        ArgumentNullException.ThrowIfNull(definicoesDosDerivados);
        Avaliacao = avaliacao;
        Derivados = new ReadOnlyDictionary<string, JsonElement>(new Dictionary<string, JsonElement>(derivados, StringComparer.Ordinal));
        DefinicoesDosDerivados = new ReadOnlyDictionary<string, DefinicaoDaResposta>(new Dictionary<string, DefinicaoDaResposta>(definicoesDosDerivados, StringComparer.Ordinal));
        ArquivosConfirmados = arquivosConfirmados is null ? null! : Array.AsReadOnly(arquivosConfirmados.ToArray());
        Municipios = municipios;
        DatasDeReferenciaDosDerivados = new ReadOnlyDictionary<string, DateOnly>(new Dictionary<string, DateOnly>(datas ?? new Dictionary<string, DateOnly>(), StringComparer.Ordinal));
    }

    public DateOnly? ReferenciaDaFaixaEtaria { get; init; }

    /// <summary>As exigências e pessoas com arquivo anexado ainda não aceito.</summary>
    public IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)> DocumentosAnexadosSemAceite { get; init; } =
        new HashSet<(Guid, string?)>();

    /// <summary>A resposta sobre o vínculo ativo que a avaliação usou; nula sem resposta e no envio da inscrição.</summary>
    public VinculoVerificado? Vinculo { get; init; }

    public ResultadoDaAvaliacaoDaInscricao Avaliacao { get; }
    public IReadOnlyDictionary<string, JsonElement> Derivados { get; }
    public IReadOnlyDictionary<string, DefinicaoDaResposta> DefinicoesDosDerivados { get; }
    public IReadOnlyList<ArquivoConfirmado> ArquivosConfirmados { get; }
    public MunicipiosConferidos? Municipios { get; }
    public IReadOnlyDictionary<string, DateOnly> DatasDeReferenciaDosDerivados { get; }

    public IEnumerable<FieldError> RecusasDosDerivados() =>
        PreenchimentoDoCandidato.ConferirValores(Derivados, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(),
            DefinicoesDosDerivados, new Dictionary<string, IReadOnlySet<string>>());

    public IReadOnlyList<DocumentoDoComprovante> DocumentosDoComprovante() =>
        Services.DocumentosDoComprovante.Compor(Avaliacao.Documentos, ArquivosConfirmados, DocumentosAnexadosSemAceite);
}
