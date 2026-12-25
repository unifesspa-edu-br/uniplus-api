namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Ofertas de curso de um quadro institucional: a ampla concorrência e as modalidades que o teste declarar.</summary>
internal static class OfertasDaIndicacaoDeTeste
{
    internal static ConfiguracaoDistribuicaoVagas Oferta(Guid ofertaCursoId, string curso, string cidade, params string[] modalidades)
    {
        Result<ConfiguracaoDistribuicaoVagas> oferta = ConfiguracaoDistribuicaoVagas.Criar(ofertaCursoId, new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 40 + (5 * modalidades.Length),
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
            Modalidades = [Ampla(), .. modalidades.Select(Suplementar)],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = Copia(curso, cidade) });
        return oferta.Value ?? throw new InvalidOperationException(string.Join("; ", oferta.Errors.Select(static erro => erro.Error.Message)));
    }

    private static CopiaDaOfertaDeCurso Copia(string curso, string cidade) =>
        CopiaDaOfertaDeCurso.Criar("OFERTA_DE_TESTE", curso, "Bacharelado", "Instituto de teste", cidade, "INTEGRAL", ["MATUTINO"]).Value!;

    private static ModalidadeSelecionada Ampla() => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas)
            with
        { RegraRemanejamento = null, BaseLegal = "base legal" }, 40).Value!;

    private static ModalidadeSelecionada Suplementar(string codigo) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal) with
        {
            RegraRemanejamento = RegraRemanejamentoModalidade.DestinoUnico,
            RemanejamentoDestino = "AC",
            AcaoQuandoIndeferido = "RETIRA_A_MODALIDADE",
            BaseLegal = "base legal",
        }, 5).Value!;
}
