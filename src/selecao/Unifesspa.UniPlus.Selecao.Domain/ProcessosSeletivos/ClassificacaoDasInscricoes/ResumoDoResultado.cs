namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O código SHA-256 que identifica um resultado: dois cálculos com o mesmo resultado têm o mesmo resumo, e qualquer diferença nas posições,
/// no critério que desempatou, nas vagas, na lista de espera, nas notas finais, no valor de cada edição do ENEM,
/// nas eliminações, na falta à Redação ou na edição usada o muda.
/// </summary>
/// <remarks>
/// <para>
/// O que pertence à versão publicada, como o identificador da etapa do ENEM, não entra: o cálculo já guarda qual versão usou, e uma versão
/// nova que não muda o resultado de ninguém tem de dar o mesmo resumo. A nota de cada área do ENEM também não entra, porque é dado de
/// entrada: ela só muda o resumo quando muda o resultado. O mesmo vale para as modalidades em que a pessoa concorre, que aparecem no resumo
/// pelas vagas e pela lista de espera.
/// </para>
/// <para>
/// O conteúdo segue a ordem fixa de <see cref="ClassificacaoCalculada"/>. Os nomes dos campos e das situações fazem parte dele: trocá-los
/// muda o resumo de resultados já calculados.
/// </para>
/// </remarks>
public static class ResumoDoResultado
{
    public static string De(ClassificacaoCalculada resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        return HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(new JsonObject
        {
            ["situacao"] = resultado.Situacao.ToString(),
            ["ofertas"] = Lista(resultado.Ofertas, Oferta),
            ["listasDeEspera"] = resultado is ClassificacaoConcluida concluida ? Lista(concluida.ListasDeEspera, ListaDaOferta) : null,
        }));
    }

    private static JsonObject Oferta(ClassificacaoDaOferta oferta) => new()
    {
        ["oferta"] = oferta.OfertaCursoOrigemId,
        ["participacoes"] = Lista(oferta.Participacoes, Participacao),
        ["vagas"] = Lista(oferta.Vagas, Vagas),
        ["preenchidas"] = Lista(oferta.Preenchidas, Preenchida),
    };

    private static JsonObject Participacao(ParticipacaoNaClassificacao participacao) => new()
    {
        ["inscricao"] = participacao.InscricaoId,
        ["opcao"] = participacao.NumeroDaOpcao,
        ["nota"] = Nota(participacao.Nota?.Valor),
        ["notaSemAcrescimo"] = Nota(participacao.Nota?.SemAcrescimo),
        ["acrescimoAplicado"] = participacao.Nota?.AcrescimoAplicado,
        ["posicao"] = participacao.Posicao?.Posicao,
        ["empateSemCriterio"] = participacao.Posicao?.EmpateSemCriterio,
        ["desempate"] = Desempate(participacao.Posicao?.Desempate),
        ["emDisputaPelaUltimaVaga"] = participacao.EmDisputaPelaUltimaVaga,
        ["edicoes"] = Lista(participacao.Edicoes.Comparadas, Edicao),
        ["edicaoUsada"] = participacao.Edicoes.Usada?.Comparada.Edicao.Edicao.Codigo,
        ["motivoDaEscolha"] = participacao.Edicoes.Usada?.Motivo.ToString(),
        ["areaDoDesempate"] = participacao.Edicoes.Usada?.AreaQueDecidiu,
    };

    private static JsonObject? Desempate(CriterioQueDesempatou? criterio) => criterio is null ? null : new()
    {
        ["ordem"] = criterio.Ordem,
        ["regra"] = criterio.Codigo,
        ["versao"] = criterio.Versao,
        ["area"] = criterio.AreaDoEnem,
    };

    private static JsonObject Edicao(EdicaoDoEnemComparada comparada) => new()
    {
        ["edicao"] = comparada.Edicao.Edicao.Codigo,
        ["valorComparado"] = Nota(comparada.ValorComparado),
        ["valorSemAcrescimo"] = Nota(comparada.Nota?.SemAcrescimo),
        ["faltouARedacao"] = comparada.FaltouARedacao,
        ["eliminacoes"] = Lista(comparada.Eliminacoes, Eliminacao),
    };

    private static JsonObject Eliminacao(EliminacaoAtingida eliminacao) => new()
    {
        ["posicao"] = eliminacao.Posicao,
        ["regra"] = eliminacao.Regra.Codigo,
        ["versao"] = eliminacao.Regra.Versao,
    };

    private static JsonObject Vagas(VagasDaModalidadeNoCalculo vagas) => new()
    {
        ["modalidade"] = vagas.Modalidade,
        ["ofertadas"] = vagas.Ofertadas,
        ["preenchidas"] = vagas.Preenchidas,
        ["semCandidato"] = vagas.SemCandidato,
        ["emDisputa"] = vagas.EmDisputa,
        ["naoCalculadas"] = vagas.NaoCalculadas,
        ["modalidadeUtilizadaNaDisputa"] = vagas.ModalidadeUtilizadaNaDisputa,
    };

    private static JsonObject Preenchida(VagaPreenchida vaga) => new()
    {
        ["ordem"] = vaga.OrdemDePreenchimento,
        ["inscricao"] = vaga.InscricaoId,
        ["modalidadeDaVaga"] = vaga.ModalidadeDaVaga,
        ["modalidadeUtilizada"] = vaga.ModalidadeUtilizada,
    };

    private static JsonObject ListaDaOferta(ListaDeEsperaMontada lista) => new()
    {
        ["oferta"] = lista.OfertaCursoOrigemId,
        ["modalidades"] = Lista(lista.Modalidades, ListaDaModalidade),
    };

    private static JsonObject ListaDaModalidade(ListaDeEsperaDaModalidade lista) => new()
    {
        ["modalidade"] = lista.Modalidade,
        ["colocacoes"] = Lista(lista.Colocacoes, Colocacao),
    };

    private static JsonObject Colocacao(ColocacaoNaListaDeEspera colocacao) => new()
    {
        ["colocacao"] = colocacao.Colocacao,
        ["inscricao"] = colocacao.InscricaoId,
        ["empateSemCriterio"] = colocacao.EmpateSemCriterio,
    };

    private static JsonArray Lista<T>(IReadOnlyList<T> itens, Func<T, JsonObject> conteudo) => [.. itens.Select(conteudo)];

    // Sempre com as mesmas casas: 800 e 800,00 são a mesma nota.
    internal static string? Nota(decimal? nota) => nota is { } valor ? HashCanonicalComputer.SerializeDecimalCanonical(valor, NotaFinal.Escala) : null;
}
