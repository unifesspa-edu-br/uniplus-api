namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class PendenciasDasExigencias
{
    /// <summary>
    /// O formulário de cada exigência é um formulário do processo, ligado à fase dela: a escrita confere só a
    /// fase, e a existência do formulário é exigida aqui, na publicação e na retificação.
    /// </summary>
    internal static IReadOnlyList<FieldError> PendenciasDoFormularioDasExigencias(ConfiguracaoDeclarada configuracao) =>
        RegrasDasExigencias.FormularioDasExigencias(
            configuracao,
            configuracao.Exigencias.DocumentosExigidos,
            CaminhosDasExigencias.NaLista("exigencias", configuracao.Exigencias.DocumentosExigidos.Count));

    /// <summary>Algum documento exigido cita um formulário que o processo não tem e que a leitura não adotou: a conferência dele não foi feita.</summary>
    internal static bool AlgumaCitaFormularioNaoLido(ConfiguracaoDeclarada configuracao) =>
        configuracao.Exigencias.DocumentosExigidos.Any(documento =>
            !configuracao.Coleta.FormulariosDeclarados.Any(formulario => formulario.Codigo == documento.FormularioCodigo)
            && configuracao.Origem.FormularioPodeTerFicadoDeFora(documento.FormularioCodigo.Valor));

    /// <summary>
    /// Pendências dos documentos exigidos, conferidas pela publicação e pela sucessão de versão
    /// (retificação), sempre <b>depois</b> da pendência do cronograma.
    /// </summary>
    /// <remarks>
    /// Uma exigência <c>CONDICIONAL</c> sem nenhuma condição de gatilho viva e que
    /// <see cref="DocumentoExigido.DeterminaResultado"/> é "exigência morta": nunca seria cobrada de
    /// ninguém. A decisão sobre o que é exigido para cada modalidade é do gate de conformidade legal
    /// (<see cref="Services.AvaliadorConformidadeLegal.Avaliar"/>), com base no que está configurado.
    /// </remarks>
    internal static IReadOnlyList<FieldError> PendenciasDasExigenciasDocumentais(ConfiguracaoDeclarada configuracao) =>
        [.. configuracao.Exigencias.DocumentosExigidos.Select(static (exigencia, posicao) => (exigencia, posicao))
            .Where(static item => item.exigencia.Aplicabilidade == Aplicabilidade.Condicional
                && item.exigencia.Condicoes.Count == 0 && item.exigencia.DeterminaResultado())
            .Select(static item => new FieldError($"exigencias[{item.posicao}]", new DomainError(
                "DocumentoExigido.CondicionalVaziaDeterminaResultado",
                "A exigência condicional determina resultado, mas não tem condição de gatilho. Inclua uma condição ou ajuste a aplicabilidade e a consequência da exigência.")))];
}
