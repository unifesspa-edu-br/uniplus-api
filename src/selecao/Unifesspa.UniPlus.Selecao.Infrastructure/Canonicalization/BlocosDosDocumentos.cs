namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os documentos exigidos, as obrigatoriedades, os metadados dos dados e os formulários lidos do envelope.
/// </summary>
internal sealed record BlocosDosDocumentos
{
    public IReadOnlyDictionary<Guid, ModeloDaExigencia> ModelosDasExigencias { get; init; } = new Dictionary<Guid, ModeloDaExigencia>();

    public required ResultadoConformidade? Conformidade { get; init; }

    public required IReadOnlyList<DocumentoExigido> DocumentosExigidos { get; init; }

    public required ReferenciaTemporalDados? ReferenciaTemporalDados { get; init; }

    public IReadOnlyList<Domain.ProcessosSeletivos.Dados.DatasDeReferenciaDosDados.DataDoDado> DatasDeReferenciaDosDados { get; init; } = [];

    public IReadOnlyList<Domain.ProcessosSeletivos.Dados.FormulariosDonosDosDadosCalculados.DonoDoDado> DonosDosDadosCalculados { get; init; } = [];

    public required IReadOnlyDictionary<string, MetadadoDadoCongelado>? MetadadosDadosCongelados { get; init; }

    public required IReadOnlyList<FormularioProcesso> Formularios { get; init; }

    public required IReadOnlyList<TermoExigidoFormulario> TermosExigidos { get; init; }
}
