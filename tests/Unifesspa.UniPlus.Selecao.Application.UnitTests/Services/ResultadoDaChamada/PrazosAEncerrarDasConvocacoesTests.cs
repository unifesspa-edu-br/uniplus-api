namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static CenarioDoResultadoDaChamada;

/// <summary>Quais envios das convocações têm o prazo terminado e com que fim. Pessoas fictícias.</summary>
public sealed class PrazosAEncerrarDasConvocacoesTests
{
    private const string Formulario = "HABILITACAO";
    private const int Limite = 100;
    private readonly CenarioDoResultadoDaChamada _cenario = new();
    private readonly IEncerramentoDoPrazoRepository _repositorio = Substitute.For<IEncerramentoDoPrazoRepository>();
    private readonly LoggerCapturadoDeTeste<PrazosAEncerrarDasConvocacoes> _logger = new();
    private readonly FaseCronograma _fase = FaseDeHabilitacao();

    [Fact(DisplayName = "O envio da convocação se encerra com o fim da chamada que a convocou")]
    public async Task Listar_PrazoTerminado_DevolveOFimDaChamada()
    {
        ConvocacaoView convocado = _cenario.Convocar(_cenario.Chamar(Publicar()));
        Guid envio = Pendente(convocado);

        (await ListarAsync()).Should().Equal(new EnvioAEncerrar(envio, FimDoEnvio));
    }

    [Theory(DisplayName = "Dentro do prazo, inclusive no instante do fim, não se procura envio")]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task Listar_PrazoAberto_NaoConsultaEnvios(int segundosDepoisDoFim)
    {
        Pendente(_cenario.Convocar(_cenario.Chamar(Publicar())));
        _cenario.Agora = FimDoEnvio.AddSeconds(segundosDepoisDoFim);

        (await ListarAsync()).Should().BeEmpty();
        await _repositorio.DidNotReceiveWithAnyArgs().TemEnvioDeConvocacaoAsync(default, default!, default, default);
    }

    [Fact(DisplayName = "Sem envio por encerrar, as convocações da chamada não são lidas")]
    public async Task Listar_SemEnvioPendente_NaoLeAsConvocacoes()
    {
        _cenario.Convocar(_cenario.Chamar(Publicar()));

        (await ListarAsync()).Should().BeEmpty();
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
    }

    [Fact(DisplayName = "A versão que não se lê é registrada uma vez, só com identificadores, e não impede as outras chamadas")]
    public async Task Listar_VersaoIlegivel_RegistraUmaVezESegue()
    {
        VersaoConfiguracao ilegivel = Publicar();
        VersaoConfiguracao legivel = Publicar();
        _cenario.TornarIlegivel(ilegivel);
        _cenario.Chamar(ilegivel, numero: 1);
        _cenario.Chamar(ilegivel, numero: 2);
        Guid envio = Pendente(_cenario.Convocar(_cenario.Chamar(legivel, numero: 3)));

        (await ListarAsync()).Should().Equal(new EnvioAEncerrar(envio, FimDoEnvio));

        ConferirRegistro(ilegivel.Id, "EnvelopeCodec.ConteudoInvalido");
    }

    [Fact(DisplayName = "Cada fase que não está na versão da chamada é registrada uma vez e não impede as outras")]
    public async Task Listar_FaseInexistente_RegistraESegue()
    {
        VersaoConfiguracao versao = Publicar();
        _cenario.Chamar(versao, numero: 1, faseChave: Matricula);
        _cenario.Chamar(versao, numero: 2, faseChave: Matricula);
        _cenario.Chamar(versao, numero: 3, faseChave: "outra_fase");
        Guid envio = Pendente(_cenario.Convocar(_cenario.Chamar(versao, numero: 4)));

        (await ListarAsync()).Should().Equal(new EnvioAEncerrar(envio, FimDoEnvio));

        _logger.Registros.Should().HaveCount(2).And.OnlyContain(registro => Equals(registro.Propriedades["VersaoConfiguracaoId"], versao.Id));
        _logger.Registros.Select(static registro => (string)registro.Propriedades["Motivo"]!).Should().SatisfyRespectively(
            static motivo => motivo.Should().Contain(Matricula), static motivo => motivo.Should().Contain("outra_fase"));
    }

    private void ConferirRegistro(Guid versao, string motivo)
    {
        RegistroDeLog registro = _logger.Registros.Should().ContainSingle().Which;
        registro.Nivel.Should().Be(LogLevel.Error);
        registro.Propriedades.Where(static p => p.Key != "{OriginalFormat}").Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["ProcessoSeletivoId"] = _cenario.ProcessoId,
            ["VersaoConfiguracaoId"] = versao,
            ["Motivo"] = motivo,
        });
    }

    private VersaoConfiguracao Publicar() =>
        _cenario.Publicar(new(_fase) { Formularios = [FormularioComFim(_fase, FimDoEnvio)] });

    private Guid Pendente(ConvocacaoView convocado)
    {
        Guid envio = Guid.CreateVersion7();
        _repositorio.TemEnvioDeConvocacaoAsync(_cenario.ProcessoId, Formulario, FimDoEnvio, Arg.Any<CancellationToken>()).Returns(true);
        _repositorio.ListarPreenchimentosDasConvocacoesAsync(_cenario.ProcessoId, Formulario,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { convocado.Id })), Limite, Arg.Any<CancellationToken>())
            .Returns([envio]);
        return envio;
    }

    private Task<IReadOnlyList<EnvioAEncerrar>> ListarAsync() => new PrazosAEncerrarDasConvocacoes(
        new ChamadasDoProcesso(_cenario.Chamadas, _cenario.Processos, _cenario.Codecs), _cenario.Convocacoes, _repositorio, _logger)
        .ListarAsync(_cenario.ProcessoId, _cenario.Agora, Limite, CancellationToken.None);
}
