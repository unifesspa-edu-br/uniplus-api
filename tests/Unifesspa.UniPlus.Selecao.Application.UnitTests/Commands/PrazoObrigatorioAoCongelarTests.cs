namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PrazoObrigatorioAoCongelarTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_PrazoObrigatorioMenorQueInscricao_Recusa(bool encurtarInicio)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de teste");
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.ColetaInscricao);
        processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.DeclararPrazoDeEnvio(new(
            encurtarInicio ? fase.Inicio!.Value.AddHours(1) : fase.Inicio,
            encurtarInicio ? fase.Fim : fase.Fim!.Value.AddHours(-1)));

        Codigos(processo).Should().Contain(FormularioProcessoErrorCodes.PrazoMenorQueInscricao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_PrazoDeInscricaoAusenteOuIgual_Aceita(bool declararPrazo)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de teste");
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.ColetaInscricao);
        if (declararPrazo)
            processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.DeclararPrazoDeEnvio(new(fase.Inicio, fase.Fim));

        Codigos(processo).Should().NotContain(FormularioProcessoErrorCodes.PrazoMenorQueInscricao);
    }

    [Fact]
    public void Conferir_PrazoDaHabilitacaoMenorQueFase_Aceita()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de teste");
        FaseCronograma inscricao = processo.CronogramaFases.Single();
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("habilitacao").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(2, inscricao.Inicio, inscricao.Fim, UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([ProdutoDaFase.Criar("HABILITACAO", PapelDaPublicacaoPrevista.Definitivo)], null), []).Value!;
        processo.DefinirCronogramaFases([inscricao, fase], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, fase.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).IsSuccess.Should().BeTrue();
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(fase.Inicio!.Value.AddHours(1), fase.Fim!.Value.AddHours(-1)));

        Codigos(processo).Should().NotContain(FormularioProcessoErrorCodes.PrazoMenorQueInscricao);
    }

    [Theory]
    [InlineData(OperacaoQueCongela.Publicar)]
    [InlineData(OperacaoQueCongela.Retificar)]
    public async Task Congelar_PrazoObrigatorioMenorQueInscricao_Recusa(OperacaoQueCongela operacao)
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(operacao);
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single(f => f.ColetaInscricao);
        cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.DeclararPrazoDeEnvio(new(fase.Inicio, fase.Fim!.Value.AddHours(-1)));

        (Result resposta, _) = await cenario.ExecutarAsync();

        resposta.Errors.Select(e => e.Error.Code).Should().Contain(FormularioProcessoErrorCodes.PrazoMenorQueInscricao);
    }

    private static IEnumerable<string> Codigos(ProcessoSeletivo processo) =>
        ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors.Select(e => e.Error.Code);
}
