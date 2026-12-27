namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>
/// Com documento reenviado por reexaminar, o recurso ainda não é da banca que julga: ela não o consulta nem o lê, e nenhum ato do
/// julgamento é aceito (UNI-REQ-0633).
/// </summary>
public sealed class ReexamePendenteNaBancaQueJulgaTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();

    private static void ConferirPendencia<T>(Result<T> resultado) =>
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Contain(Codigos.ReexamePendente);

    [Fact]
    public async Task ProporEVotar_ComReexamePendente_SaoRecusados()
    {
        _cenario.Propor();
        _cenario.AguardarReexame();

        ConferirPendencia(await _cenario.RegistrarPropostaAsync());
        ConferirPendencia(await _cenario.VotarAsync(SentidoDoMotivo.Favoravel.Codigo()));
    }

    [Fact]
    public async Task EncerrarDevolverEDecidir_ComReexamePendente_SaoRecusados()
    {
        await _cenario.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        _cenario.AguardarReexame();

        ConferirPendencia(await _cenario.EncerrarAsync());
        ConferirPendencia(await _cenario.DevolverAsync());
        ConferirPendencia(await _cenario.DecidirAsync(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task ConsultaELeituraDoRecurso_ComReexamePendente_RespondemComoInexistenteSemRegistrarAcesso()
    {
        _cenario.AguardarReexame();

        (await _cenario.ConsultarAsync()).Error!.Code.Should().Be(Codigos.JulgamentoNaoEncontrado);
        (await _cenario.AbrirRecursoAsync()).Error!.Code.Should().Be(Codigos.JulgamentoNaoEncontrado);

        _cenario.Acesso.ReceivedCalls().Should().NotContain(chamada => chamada.GetMethodInfo().Name.StartsWith("Registrar", StringComparison.Ordinal));
        _cenario.Numeros.ReceivedCalls().Should().BeEmpty();
        _cenario.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task ConsultaELeituraDoRecurso_DepoisDoReexame_Respondem()
    {
        _cenario.AguardarReexame();
        _cenario.ConcluirReexame();

        (await _cenario.ConsultarAsync()).ValorEsperado().Situacao.Codigo.Should().Be("PRONTO_PARA_JULGAR");
        (await _cenario.AbrirRecursoAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ConsultaELeituraDoRecurso_ComOPrazoAberto_SeguemSoARegraDoPrazo()
    {
        _cenario.AguardarReexame();
        _cenario.Relogio.AdjustTime(BancaDeTeste.Dia(0));

        (await _cenario.ConsultarAsync()).ValorEsperado().Situacao.Codigo.Should().Be("AGUARDANDO_FIM_DO_PRAZO");
        (await _cenario.AbrirRecursoAsync()).Error!.Code.Should().Be(Codigos.PrazoEmCurso);
    }
}
