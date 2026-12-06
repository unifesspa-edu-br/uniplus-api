namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

internal static class RegrasDasModalidadesNasOfertas
{
    /// <summary>
    /// A regra congelada tem a forma que a natureza da modalidade pede no cadastro: toda cláusula de
    /// uma cota da lei exige a opção pelas cotas, e toda cláusula de uma ação afirmativa a recusa, salvo
    /// a que se soma às cotas, que não a cita. A cópia que não a tem não veio do cadastro como ele é
    /// hoje, e a distribuição de vagas tem de ser gravada de novo.
    /// </summary>
    internal static IReadOnlyList<FieldError> RegraIncoerenteComANatureza(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicaoVagas, OrigemNoDocumento? origem = null) =>
        [.. ModalidadeNaOferta.Ocorrencias(distribuicaoVagas, origem).Where(static ocorrencia => IncoerenteComANatureza(ocorrencia.Modalidade))
            .DistinctBy(static ocorrencia => ocorrencia.Modalidade.Codigo, StringComparer.Ordinal)
            .Select(static ocorrencia => new FieldError(ocorrencia.Campo, new DomainError(
                ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza,
                $"A regra de aplicabilidade da modalidade {ocorrencia.Modalidade.CodigoENome} não tem a forma que a natureza dela pede. Grave a distribuição de vagas de novo para copiar a regra do cadastro.")))];

    private static bool IncoerenteComANatureza(ModalidadeSelecionada modalidade) => modalidade.NaturezaLegal switch
    {
        NaturezaLegalModalidade.CotaReservada => !OpcaoPelasCotasDaLei.TodaClausulaExige(modalidade.RegraDeAplicabilidade, optou: true),
        NaturezaLegalModalidade.AcaoAfirmativa => !OpcaoPelasCotasDaLei.RegraTemAFormaDaAcaoAfirmativa(modalidade.Codigo, modalidade.RegraDeAplicabilidade),
        _ => false,
    };

    /// <summary>A cópia cujo remanejamento não corresponde à natureza exige nova gravação da distribuição.</summary>
    internal static IReadOnlyList<FieldError> RemanejamentoIncoerenteComANatureza(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicaoVagas, OrigemNoDocumento? origem = null) =>
        [.. ModalidadeNaOferta.Ocorrencias(distribuicaoVagas, origem)
            .Where(static ocorrencia => !ModalidadeSelecionada.RemanejamentoCoerenteComANatureza(ocorrencia.Modalidade.NaturezaLegal, ocorrencia.Modalidade.RegraRemanejamento))
            .DistinctBy(static ocorrencia => ocorrencia.Modalidade.Codigo, StringComparer.Ordinal)
            .Select(static ocorrencia => new FieldError(ocorrencia.Campo, new DomainError(
                ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza,
                $"O remanejamento da modalidade {ocorrencia.Modalidade.CodigoENome} não é o que a natureza dela pede. Grave a distribuição de vagas de novo para copiar o remanejamento do cadastro.")))];

    /// <summary>A modalidade tem uma regra de aplicabilidade só no processo, pois dela sai quem concorre a ela.</summary>
    internal static IReadOnlyList<FieldError> RegraDeAplicabilidadeDivergenteEntreOfertas(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicaoVagas, OrigemNoDocumento? origem = null) =>
        RecusasDeAplicabilidadeDivergente(ModalidadeNaOferta.Ocorrencias(distribuicaoVagas, origem), origem);

    internal static DomainError? RegraDeAplicabilidadeDivergente(IEnumerable<ModalidadeSelecionada> modalidades) =>
        PrimeiraRecusa(RecusasDeAplicabilidadeDivergente(modalidades.Select(static (modalidade, posicao) => new ModalidadeNaOferta(0, posicao, modalidade))));

    internal static DomainError? PrimeiraRecusa(IReadOnlyList<FieldError> recusas) => recusas.Count == 0 ? null : recusas[0].Error;

    private static IReadOnlyList<FieldError> RecusasDeAplicabilidadeDivergente(IEnumerable<ModalidadeNaOferta> ocorrencias, OrigemNoDocumento? origem = null) =>
        [.. ocorrencias.GroupBy(static ocorrencia => ocorrencia.Modalidade.Codigo, StringComparer.Ordinal)
            .Select(static grupo => grupo.Skip(1).FirstOrDefault(ocorrencia =>
                !ocorrencia.Modalidade.RegraDeAplicabilidade.MesmoConteudo(grupo.First().Modalidade.RegraDeAplicabilidade)))
            .OfType<ModalidadeNaOferta>()
            .OrderBy(ocorrencia => (origem ?? OrigemNoDocumento.Identidade).PosicaoDeOrigem("distribuicaoVagas", ocorrencia.Oferta))
            .ThenBy(ocorrencia => ocorrencia.PosicaoNoDocumento(origem))
            .Select(static ocorrencia => new FieldError(ocorrencia.Campo, new DomainError(
                ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente,
                $"A modalidade {ocorrencia.Modalidade.CodigoENome} foi gravada com regras de aplicabilidade diferentes entre cursos. Grave a distribuição de vagas de novo para todos os cursos.")))];

}
