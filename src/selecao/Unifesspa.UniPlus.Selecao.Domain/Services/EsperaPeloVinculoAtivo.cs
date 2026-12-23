namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Enums;

using Errors;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

using ValueObjects;

/// <summary>
/// Os documentos que ainda não se sabe se são exigidos porque o vínculo ativo de graduação não foi verificado. A pessoa não
/// informa esse dado: ela pede a verificação de novo, e por isso a recusa é outra.
/// </summary>
internal sealed class EsperaPeloVinculoAtivo(AvaliacaoFormulario formulario)
{
    /// <summary>A recusa do envio, uma só e sem campo: o que falta não está em nenhum documento nem em nenhuma pergunta.</summary>
    internal static FieldError Recusa { get; } = new(null, new DomainError(
        PreenchimentoDaConvocacaoErrorCodes.VinculoNaoVerificado,
        "Ainda não conseguimos verificar se você tem vínculo ativo de graduação na Unifesspa. Use «Verificar de novo» e envie depois da verificação."));

    /// <summary>
    /// Se a falta da verificação impede o envio destes documentos, que são um só ou os de um grupo de quantidade mínima.
    /// </summary>
    internal bool Impede(IReadOnlyList<DocumentoAvaliado> documentos, bool saoDeGrupo, IReadOnlySet<Guid> foraDaContagem)
    {
        DocumentoAvaliado[] queEsperam = [.. documentos.Where(Espera)];
        return saoDeGrupo
            ? GrupoQueAguardaDado.Decidir(documentos, queEsperam, foraDaContagem) is not null
            : queEsperam.Any(GrupoQueAguardaDado.EhObrigatorioSemDecisao);
    }

    /// <summary>Se a verificação do vínculo é o único dado que falta para saber se o documento é exigido.</summary>
    internal bool EhOUnicoDadoQueFalta(DocumentoAvaliado documento) =>
        Espera(documento)
        && !FaltaSaberDeQuem(documento)
        && !documento.Documento.Condicoes.Any(c => !EhOVinculo(c.Dado) && FaltaValor(documento, c.Dado));

    private bool Espera(DocumentoAvaliado documento) =>
        documento.Situacao == SituacaoDoDocumento.PodeSerExigido
        && documento.Documento.Condicoes.Any(c => EhOVinculo(c.Dado) && FaltaValor(documento, c.Dado));

    // A exigência por pessoa sem pessoa nenhuma ainda não sabe a quem se aplica.
    private static bool FaltaSaberDeQuem(DocumentoAvaliado documento) =>
        documento is { GrupoDoFormularioParaRepeticao: not null, OcorrenciaId: null };

    private bool FaltaValor(DocumentoAvaliado documento, string dado) =>
        (DaPessoa(documento)?.GetValueOrDefault(dado) ?? formulario.Dados.GetValueOrDefault(dado))
            is null or { Estado: EstadoDado.Indeterminado };

    private IReadOnlyDictionary<string, DadoResolvido>? DaPessoa(DocumentoAvaliado documento) => formulario.Grupos
        .FirstOrDefault(g => g.Codigo == documento.GrupoDoFormularioParaRepeticao)?.Ocorrencias
        .FirstOrDefault(o => o.Id == documento.OcorrenciaId)?.Dados;

    private static bool EhOVinculo(string dado) => string.Equals(dado, ExigenciasDoVinculoAtivo.CodigoDoDado, StringComparison.Ordinal);
}
