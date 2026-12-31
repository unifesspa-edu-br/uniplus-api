namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TomadaDaPosseDasSalasTests
{
    private readonly CenarioDaAgendaDeTeste _cenario = new("VIDEOCONFERENCIA");
    private readonly IGravacaoEmTransacaoCurta _gravacao = Substitute.For<IGravacaoEmTransacaoCurta>();
    private readonly IParametrosDaEntrevistaRepository _parametros = Substitute.For<IParametrosDaEntrevistaRepository>();

    public TomadaDaPosseDasSalasTests()
    {
        _gravacao.ExecutarAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<Func<CancellationToken, Task>>()(chamada.Arg<CancellationToken>()));
    }

    [Fact]
    public async Task TomarAsync_SessaoAusente_NaoTomaPosse()
    {
        TomadaDaPosse resultado = await TomarAsync(Guid.NewGuid());
        Assert.Null(resultado.Posse);
        Assert.Null(resultado.TentarEm);
    }

    [Fact]
    public async Task TomarAsync_SemSalasOuSemTrabalho_NaoTomaPosse()
    {
        SessaoAgendada sessao = Sessao();
        Assert.Null((await TomarAsync(sessao.Id)).Posse);
        sessao.AtualizarSalas(true);
        sessao.Salas!.Cancelar();
        TomadaDaPosse resultado = await TomarAsync(sessao.Id);
        Assert.Null(resultado.Posse);
        Assert.Null(resultado.TentarEm);
    }

    [Fact]
    public async Task TomarAsync_PosseValida_AguardaVencimento()
    {
        SessaoAgendada sessao = SessaoComSalas();
        sessao.Salas!.TomarPosse(Guid.NewGuid(), CenarioDaAgendaDeTeste.Instante);
        TomadaDaPosse resultado = await TomarAsync(sessao.Id);
        Assert.Null(resultado.Posse);
        Assert.Equal(sessao.Salas.PosseAte, resultado.TentarEm);
    }

    [Fact]
    public async Task TomarAsync_TodasAsSalasAguardam_DevolveMenorData()
    {
        SessaoAgendada sessao = SessaoComSalas();
        sessao.Salas!.Entrevista.FalhaTemporaria(CenarioDaAgendaDeTeste.Instante);
        sessao.Salas.Discussao.FalhaDefinitiva(CenarioDaAgendaDeTeste.Instante);
        sessao.Salas.Discussao.Reconfigurar();
        sessao.Salas.Discussao.FalhaTemporaria(CenarioDaAgendaDeTeste.Instante.AddSeconds(2));
        TomadaDaPosse resultado = await TomarAsync(sessao.Id);
        Assert.Null(resultado.Posse);
        Assert.Equal(CenarioDaAgendaDeTeste.Instante.AddSeconds(10), resultado.TentarEm);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task TomarAsync_EscolhaDaGravacao_PreparaTrabalho(bool? escolha)
    {
        SessaoAgendada sessao = SessaoComSalas();
        if (escolha is not null) DefinirGravacao(sessao, escolha.Value);
        TomadaDaPosse resultado = await TomarAsync(sessao.Id);
        PosseDasSalas posse = Assert.IsType<PosseDasSalas>(resultado.Posse);
        Assert.True(posse.Entrevista!.GravacaoDesejada);
        Assert.Equal(escolha ?? true, posse.Discussao!.GravacaoDesejada);
        Assert.Matches("^[0-9a-v]{26}$", posse.Entrevista.EventoId);
        Assert.Matches("^[0-9a-v]{26}$", posse.Discussao.EventoId);
        Assert.Equal($"{sessao.Id:N}-entrevista", posse.Entrevista.MarcaDaOperacao);
        Assert.Equal(posse.Ate.AddSeconds(-30), posse.Entrevista.ComecarAte);
        Assert.Equal("PosseDasSalas", posse.ToString());
    }

    [Fact]
    public async Task TomarAsync_PosseVencidaEPrazoDeUmaSala_ReservaSomenteOutraSemTrocarIdentificador()
    {
        SessaoAgendada sessao = SessaoComSalas();
        sessao.Salas!.TomarPosse(Guid.NewGuid(), CenarioDaAgendaDeTeste.Instante.AddMinutes(-3));
        sessao.Salas.Entrevista.ReservarEvento("identificador-anterior");
        sessao.Salas.Discussao.FalhaTemporaria(CenarioDaAgendaDeTeste.Instante);
        PosseDasSalas posse = (await TomarAsync(sessao.Id)).Posse!;
        Assert.Equal("identificador-anterior", posse.Entrevista!.EventoId);
        Assert.Null(posse.Discussao);
    }

    [Fact]
    public async Task TomarAsync_SalasProntasSoComConvites_NaoLeAEscolhaDaGravacao()
    {
        SessaoAgendada sessao = SessaoComSalas();
        foreach (SalaDaSessao sala in new[] { sessao.Salas!.Entrevista, sessao.Salas.Discussao })
        {
            sala.ReservarEvento("evento");
            sala.EventoCriado();
            sala.ConferenciaDisponivel("spaces/sala");
            sala.RegistrarConfiguracao(restrita: true, gravacaoConfere: true);
        }
        PosseDasSalas posse = (await TomarAsync(sessao.Id)).Posse!;
        Assert.Equal(SituacaoDaSala.Pronta, posse.Discussao!.Situacao);
        await _parametros.DidNotReceiveWithAnyArgs().ObterUltimaAsync(default, default, default);
    }

    private SessaoAgendada Sessao()
    {
        SessaoAgendada sessao = _cenario.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        _cenario.Agenda.ObterNaBancaAsync(sessao.Id, sessao.BancaId, Arg.Any<CancellationToken>()).Returns(sessao);
        return sessao;
    }

    private SessaoAgendada SessaoComSalas()
    {
        SessaoAgendada sessao = Sessao();
        sessao.AtualizarSalas(true);
        return sessao;
    }

    private Task<TomadaDaPosse> TomarAsync(Guid sessaoId) => new TomadaDaPosseDasSalas(
        _gravacao, _cenario.Agenda, _parametros, _cenario.Configuracoes(), _cenario.Relogio)
        .TomarAsync(new AtualizarSalasDaSessao(_cenario.Banca.ProcessoSeletivoId, _cenario.Banca.BancaId, sessaoId), CancellationToken.None);

    private void DefinirGravacao(SessaoAgendada sessao, bool escolha)
    {
        DefinicaoDosParametrosDaEntrevista definicao = DefinicaoDosParametrosDaEntrevista.Registrar(sessao.ProcessoSeletivoId, sessao.BancaId, null,
            ParametrosDaEntrevista.Conferir(30, null, null, null, escolha).Value!, CenarioDaAgendaDeTeste.Presidencia, CenarioDaAgendaDeTeste.Instante);
        _parametros.ObterUltimaAsync(sessao.ProcessoSeletivoId, sessao.BancaId, Arg.Any<CancellationToken>()).Returns(definicao);
    }
}
