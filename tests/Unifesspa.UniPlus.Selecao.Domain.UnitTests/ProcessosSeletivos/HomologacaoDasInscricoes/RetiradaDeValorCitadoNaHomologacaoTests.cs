namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class RetiradaDeValorCitadoNaHomologacaoTests
{
    [Fact(DisplayName = "Redefinir distribuição de vagas removendo modalidade citada só na homologação é recusado")]
    public void DefinirDistribuicaoVagas_RemoveModalidadeCitadaSoNaHomologacao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeCitadaNaHomologacao();

        Result resultado = processo.DefinirDistribuicaoVagas([DistribuicaoCom("AC")], DadosDeModalidadeDeTeste.DoCatalogo);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.ModalidadeReferenciadaPorExigenciaViva");
        resultado.Error.Message.Should().Contain("homologação das inscrições");
    }

    [Fact(DisplayName = "Redefinir atendimento especializado removendo condição citada só na homologação é recusado")]
    public void DefinirAtendimentoEspecializado_RemoveCondicaoCitadaSoNaHomologacao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComCondicaoCitadaNaHomologacao();

        Result resultado = processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.CondicaoAtendimentoReferenciadaPorExigenciaViva");
        resultado.Error.Message.Should().Contain("homologação das inscrições");
        resultado.Error.Message.Should().NotContain("gatilho documental");
    }

    private static ProcessoSeletivo ProcessoComModalidadeCitadaNaHomologacao()
    {
        ProcessoSeletivo processo = ProcessoComEnquadramentoNaHomologacao("MODALIDADE", "LB_PPI");
        processo.DefinirDistribuicaoVagas([DistribuicaoCom("LB_PPI", "AC")], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static ProcessoSeletivo ProcessoComCondicaoCitadaNaHomologacao()
    {
        ProcessoSeletivo processo = ProcessoComEnquadramentoNaHomologacao("CONDICAO_ATENDIMENTO", "PCD");
        AtendimentoEspecializado atendimento = AtendimentoEspecializado.Criar(
            [CondicaoOfertada.Criar(Guid.CreateVersion7(), "PCD", "Pessoa com deficiência")], [], []).Value!;
        processo.DefinirAtendimentoEspecializado(atendimento).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static ProcessoSeletivo ProcessoComEnquadramentoNaHomologacao(string dado, string valor)
    {
        CondicaoDnf condicao = CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;
        PredicadoDnf enquadramento = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        CondicaoDeHomologacao homologacao = CondicaoDeHomologacao.Declarar(
            HomologacaoDasInscricoesDeTeste.CodigoDaConfirmacaoDoInep, 2026, HomologacaoDasInscricoesDeTeste.MotivoSemResultadoNoInep, enquadramento).Value!;
        RegraDeHomologacaoDasInscricoes regra = RegraDeHomologacaoDasInscricoes.Declarar(
            HomologacaoDasInscricoesDeTeste.ResultadoDaFase, [HomologacaoDasInscricoesDeTeste.Alternativa(homologacao)]);
        return ProcessoComFases(FaseComRegra(regra));
    }

    private static FaseCronograma FaseComRegra(RegraDeHomologacaoDasInscricoes regra) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(
            [ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo)],
            null,
            HomologacaoDasInscricoesDeTeste.TiposDeDecisao,
            regra),
        bancasRequeridas: []).Value!;

    private static ConfiguracaoDistribuicaoVagas DistribuicaoCom(params string[] codigos) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = codigos.Length * 10,
                PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = DistribuicaoDeVagasDeTeste.Regra(RegraDeDistribuicaoDeVagas.Institucional.Codigo()),
                Modalidades = [.. codigos.Select(Modalidade)],
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ModalidadeSelecionada Modalidade(string codigo) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { BaseLegal = "Res. Unifesspa 532/2021" }, 10).Value!;
}
