namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaDoCalculoDoParecerTests
{
    [Fact(DisplayName = "O cálculo da fase da banca é aceito, com a fase como lugar da decisão")]
    public async Task ConferirAsync_ItemDaFase_AceitaComOLugarDaFase()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();

        CalculoConferidoPelaBanca conferido = await ConferirAsync(c);

        conferido.Recusas.Should().BeEmpty();
        conferido.Calculo.Should().BeSameAs(c.Calculo);
        conferido.Lugar.Should().Be(LugarDaDecisao.DaFase(c.Fase.TipoFaseOrigemId));
    }

    [Fact(DisplayName = "O cálculo de uma etapa da fase da banca é aceito, com a etapa como lugar da decisão")]
    public async Task ConferirAsync_ItemDaEtapaDaFase_AceitaComOLugarDaEtapa()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();
        c.Calcular(Concluida(c), item: $"etapa:{c.Etapa.Id:D}|RESULTADO_CLASSIFICACAO|-");

        CalculoConferidoPelaBanca conferido = await ConferirAsync(c);

        conferido.Recusas.Should().BeEmpty();
        conferido.Lugar.Should().Be(LugarDaDecisao.DaEtapa(c.Etapa.Id));
    }

    [Fact(DisplayName = "O cálculo de outra fase, de etapa de outra fase ou de item sem lugar é tratado como inexistente")]
    public async Task ConferirAsync_ItemDeOutroLugar_NaoEncontrado()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();

        foreach (string item in (string[])[$"fase:{Guid.NewGuid():D}|RESULTADO_CLASSIFICACAO|-", $"etapa:{c.EtapaDeOutraFase.Id:D}|RESULTADO_CLASSIFICACAO|-", "sem-lugar"])
        {
            c.Calcular(Concluida(c), item);
            DeveRecusar(await ConferirAsync(c), ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido).Lugar.Should().BeNull();
        }
    }

    [Fact(DisplayName = "O cálculo que o processo não tem é recusado, e não há lugar para conferir o motivo")]
    public async Task ConferirAsync_CalculoInexistente_NaoEncontrado()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();

        CalculoConferidoPelaBanca conferido = await c.ConferenciaDoCalculo().ConferirAsync(c.Comando([0], calculoId: Guid.NewGuid()), c.Vigente, c.Pessoas, default);

        DeveRecusar(conferido, ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido).Lugar.Should().BeNull();
    }

    [Fact(DisplayName = "O cálculo feito com outra versão do edital foi substituído, mesmo sendo o mais recente")]
    public async Task ConferirAsync_CalculoDeOutraVersao_Substituido()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();
        c.Calcular(Concluida(c), versaoId: Guid.NewGuid());

        DeveRecusar(await ConferirAsync(c), ParecerDaClassificacaoErrorCodes.CalculoSubstituido).Lugar.Should().NotBeNull();
    }

    [Fact(DisplayName = "O cálculo que não é o mais recente do item foi substituído")]
    public async Task ConferirAsync_HaCalculoMaisRecente_Substituido()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();
        c.MaisRecente(Guid.NewGuid());

        DeveRecusar(await ConferirAsync(c), ParecerDaClassificacaoErrorCodes.CalculoSubstituido);
    }

    [Fact(DisplayName = "O cálculo feito com uma forma de calcular anterior foi substituído, mesmo sendo o mais recente")]
    public async Task ConferirAsync_FormaDeCalcularAlterada_Substituido()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();
        c.MaisRecente(c.Calculo.Id, versaoDoCalculo: VersaoDoCalculoDaClassificacao.Atual - 1);

        DeveRecusar(await ConferirAsync(c), ParecerDaClassificacaoErrorCodes.CalculoSubstituido);
    }

    [Fact(DisplayName = "O cálculo interrompido por empate é recusado com a quantidade de cursos e de vagas não calculadas")]
    public async Task ConferirAsync_CalculoInterrompido_DizAsQuantidades()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();
        c.Calcular(ResultadosDaClassificacaoDeTeste.Interrompida(c.Pessoas[..3]));

        CalculoConferidoPelaBanca conferido = DeveRecusar(await ConferirAsync(c), PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim);

        conferido.Recusas.Single().Error.Message.Should().Be("Há 1 curso(s) com empate sem decisão na última vaga e 1 vaga(s) não calculada(s).");
    }

    [Fact(DisplayName = "Sem cálculo informado, nada é lido")]
    public async Task ConferirAsync_SemCalculoInformado_NaoLe()
    {
        CenarioDoParecerDaClassificacao c = await CenarioDoParecerDaClassificacao.CriarAsync();

        CalculoConferidoPelaBanca conferido = await c.ConferenciaDoCalculo().ConferirAsync(c.Comando([0], calculoId: Guid.Empty), c.Vigente, c.Pessoas, default);

        (conferido.Calculo, conferido.Lugar).Should().Be((null, null));
        await c.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default!, default);
    }

    private static ClassificacaoConcluida Concluida(CenarioDoParecerDaClassificacao c) => ResultadosDaClassificacaoDeTeste.Concluida(c.Pessoas[..6]);

    private static Task<CalculoConferidoPelaBanca> ConferirAsync(CenarioDoParecerDaClassificacao c) =>
        c.ConferenciaDoCalculo().ConferirAsync(c.Comando([0]), c.Vigente, c.Pessoas, default);

    private static CalculoConferidoPelaBanca DeveRecusar(CalculoConferidoPelaBanca conferido, string codigo)
    {
        conferido.Recusas.Should().ContainSingle().Which.Should().Match<Unifesspa.UniPlus.Kernel.Results.FieldError>(
            recusa => recusa.Field == "calculoId" && recusa.Error.Code == codigo);
        return conferido;
    }
}
