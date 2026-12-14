namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

public sealed class PreparacaoDaCorrecaoParaOEnvioTests
{
    [Fact]
    public async Task Preparar_Rascunho_NaoConsultaCorrecoes()
    {
        CenarioDoEnvioDeTeste cenario = NovoCenario();
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        Result<EnvioPreparado> resultado = await PrepararAsync(cenario, cenario.Inscricao, repositorio, DivulgacaoDeTeste.DentroDoPeriodo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Correcoes.Should().BeNull();
        await repositorio.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Preparar_CorrecaoNoLimiteDoPeriodo_RespeitaFimInclusivo(int ticksDepoisDoFim, bool permitido)
    {
        CenarioDoEnvioDeTeste cenario = NovoCenario();
        (await cenario.SubmeterAsync()).IsSuccess.Should().BeTrue();
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        repositorio.ObterDaInscricaoAsync(cenario.Inscricao.Id, Arg.Any<CancellationToken>()).Returns(CorrecoesDaInscricaoVazia(cenario.Inscricao));
        Result<EnvioPreparado> resultado = await PrepararAsync(cenario, cenario.Inscricao, repositorio, DivulgacaoDeTeste.FimDoPeriodo.AddTicks(ticksDepoisDoFim));
        resultado.IsSuccess.Should().Be(permitido);
        if (!permitido) resultado.Error!.Code.Should().Be(InscricaoErrorCodes.ForaDoPeriodo);
    }

    [Fact]
    public async Task Preparar_RetiradasEmFormulariosDiferentes_SelecionaSomenteFormularioDoEnvio()
    {
        CenarioDoEnvioDeTeste cenario = NovoCenario();
        (await cenario.SubmeterAsync()).IsSuccess.Should().BeTrue();
        Inscricao inscricao = ComFormularioDeHabilitacao(cenario.Inscricao);
        CorrecoesDaInscricao correcoes = CorrecoesDaInscricaoVazia(inscricao);
        Guid retiradaDaInscricao = Guid.NewGuid();
        Guid retiradaDaHabilitacao = Guid.NewGuid();
        correcoes.MarcarRetirada("INSCRICAO", retiradaDaInscricao, inscricao.Formulario);
        correcoes.MarcarRetirada("HABILITACAO", retiradaDaHabilitacao, inscricao.Formulario);
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        repositorio.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        Result<EnvioPreparado> resultado = await PrepararAsync(cenario, inscricao, repositorio, DivulgacaoDeTeste.DentroDoPeriodo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        ConferirRetiradasSelecionadas(resultado.Value!.Correcoes!, correcoes, retiradaDaInscricao, retiradaDaHabilitacao);
    }

    private static void ConferirRetiradasSelecionadas(CorrecoesDaInscricao selecionadas, CorrecoesDaInscricao todas, Guid inscricao, Guid habilitacao)
    {
        selecionadas.Todas.Should().ContainSingle().Which.ArquivosRetirados.Should().ContainSingle().Which.Should().Be(inscricao);
        selecionadas.RecebeCorrecao("HABILITACAO").Should().BeFalse();
        todas.Todas.Single(c => c.ArquivosRetirados.Contains(habilitacao)).ArquivosRetirados.Should().ContainSingle().Which.Should().Be(habilitacao);
    }

    private static Inscricao ComFormularioDeHabilitacao(Inscricao inscricao)
    {
        FormularioDaInscricao anterior = inscricao.Formulario;
        Dictionary<string, JsonElement> respostas = new(anterior.Preenchimento.Respostas) { ["DADO_HABILITACAO"] = JsonSerializer.SerializeToElement("Original") };
        Dictionary<string, string> dados = new(anterior.FormulariosDasRespostas.Dados) { ["DADO_HABILITACAO"] = "HABILITACAO" };
        Dictionary<string, string> fases = new(anterior.FormulariosDasRespostas.FasesDosFormularios) { ["HABILITACAO"] = "HABILITACAO" };
        FormulariosDasRespostas mapa = new(dados, [], fases);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(anterior.VersaoFormularioId, anterior.Preenchimento.ComRespostas(respostas), anterior.Derivados, anterior.DefinicoesDasRespostas, mapa);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado, formulario, inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
    }

    private static CenarioDoEnvioDeTeste NovoCenario() => new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());

    private static Task<Result<EnvioPreparado>> PrepararAsync(CenarioDoEnvioDeTeste cenario, Inscricao inscricao, ICorrecaoPendenteRepository repositorio, DateTimeOffset instante)
    {
        PreparacaoDoEnvioDaInscricao preparacao = new(new PeriodoDaInscricaoResolver(cenario.Processos, cenario.Codecs, DivulgacaoDeTeste.Fuso()),
            new VersaoDaInscricaoResolver(cenario.Processos, cenario.Codecs), new ContextoDaVersaoFixadaResolver(cenario.Processos, cenario.Codecs), new RelogioFixo(instante), repositorio);
        return preparacao.PrepararAsync(inscricao, new SubmeterInscricaoCommand(ProcessoId, cenario.Pedido, PrecondicaoIfMatch.DeTags([inscricao.ETag])), CancellationToken.None);
    }

    private static CorrecoesDaInscricao CorrecoesDaInscricaoVazia(Inscricao inscricao) => new(inscricao.Id,
        inscricao.Formulario.FormulariosDasRespostas.FasesDosFormularios.Keys.ToDictionary(static codigo => codigo, static _ => Guid.NewGuid(), StringComparer.Ordinal), []);
}
