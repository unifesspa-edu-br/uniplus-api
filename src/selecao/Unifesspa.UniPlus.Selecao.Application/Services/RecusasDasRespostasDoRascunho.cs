namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Domain.Entities;
using Domain.Errors;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// As recusas por campo das respostas de um rascunho, somadas: o tipo e as opções de cada resposta que aparece e, depois,
/// as restrições que o formulário declara. Obrigatório sem resposta não recusa rascunho.
/// </summary>
internal static class RecusasDasRespostasDoRascunho
{
    /// <param name="respostas">As respostas como ficariam gravadas: o que já havia com o que foi recebido por cima.</param>
    /// <param name="grupos">As pessoas de cada grupo, na mesma condição.</param>
    /// <param name="contexto">A versão do edital contra a qual se confere.</param>
    /// <param name="formulario">A avaliação dessas respostas, que diz o que aparece e que restrição foi violada.</param>
    /// <param name="dia">O dia da gravação, de que os limites de data dependem.</param>
    public static IReadOnlyList<FieldError> Conferir(
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
        ContextoDaVersaoFixada contexto,
        AvaliacaoFormulario formulario,
        DateOnly dia) =>
    [
        .. PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(
            PreenchimentoDoCandidato.RecusasDeForma(respostas, grupos, contexto.Admitidas).Where(PreenchimentoDoCandidato.EhRecusaDeValor), formulario),
        .. RecusasDasRestricoes(AvaliacaoDaInscricao.DosFormulariosAvaliados(contexto.Configuracao, formulario), dia),
    ];

    /// <summary>
    /// Só a resposta que viola uma restrição do formulário é recusada — a ausência de resposta a um item obrigatório não é,
    /// porque o rascunho não exige obrigatórios. Cobre os itens de nível superior e os de cada ocorrência de grupo repetível: o
    /// membro do grupo responde um item como qualquer outro, e uma restrição violada ali é tão inválida quanto no nível superior.
    /// </summary>
    private static IReadOnlyList<FieldError> RecusasDasRestricoes(AvaliacaoFormulario avaliacao, DateOnly diaDoEnvio) =>
    [
        .. avaliacao.Itens
            .Where(static item => item.RestricoesVioladas.Count > 0)
            .Select(item => RecusaDaResposta.De(item.DadoCodigo, item, diaDoEnvio)),
        .. avaliacao.Grupos
            .SelectMany(grupo => grupo.Ocorrencias.SelectMany(ocorrencia => ocorrencia.Itens
                .Where(static item => item.RestricoesVioladas.Count > 0)
                .Select(item => RecusaDaResposta.De($"{grupo.Codigo}.{ocorrencia.Id}.{item.DadoCodigo}", item, diaDoEnvio)))),
    ];
}
