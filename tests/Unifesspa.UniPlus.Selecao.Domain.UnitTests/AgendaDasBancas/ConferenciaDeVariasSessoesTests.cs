namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class ConferenciaDeVariasSessoesTests
{
    private readonly PresencasDeTeste _primeira = new();
    private readonly PresencasDeTeste _segunda = new();

    [Fact]
    public void Conferir_DuasSessoesAceitas_DevolveAsDuasEmOrdem()
    {
        Result<IReadOnlyList<PresencasConferidas>> resultado = Conferir(_primeira.Presente(), _segunda.Presente());
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().HaveCount(2);
        _primeira.Sessao.RegistrarPresencas(resultado.Value![0], null, Autor).Should().ContainSingle();
        _segunda.Sessao.RegistrarPresencas(resultado.Value[1], null, Autor).Should().ContainSingle();
    }

    [Fact]
    public void Conferir_RecusasNasDuasSessoes_DevolveTodasComAsPosicoes()
    {
        _primeira.ComVoto.Add(0);
        _segunda.ComParecer.Add(0);
        Result<IReadOnlyList<PresencasConferidas>> resultado = Conferir(_primeira.Falta(), _segunda.Falta());
        Recusas(resultado).Should().Equal(
            ("sessoes[0].registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto),
            ("sessoes[1].registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaConcluida));
    }

    [Fact]
    public void Conferir_CorrecaoEmUmaSessao_ExigeUmaJustificativaEAceitaNasDuas()
    {
        _primeira.Registrar(_primeira.Falta());
        Recusas(Conferir(_primeira.Presente(), _segunda.Presente())).Should().Equal(
            ("justificativaDaCorrecao", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida));
        Conferir(_primeira.Presente(), _segunda.Presente(), justificada: true).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Conferir_JustificativaSemCorrecao_RecusaUmaVez()
    {
        Result<IReadOnlyList<PresencasConferidas>> resultado = Conferir(_primeira.Presente(), _segunda.Presente(), justificada: true);
        resultado.Errors.Should().ContainSingle().Which.Should().Be(
            new FieldError("justificativaDaCorrecao", SessaoDaBancaErrors.JustificativaSemCorrecao()));
    }

    [Fact]
    public void Conferir_SessoesImpedidas_ApontaCadaSessao()
    {
        PresencasDeUmaSessao[] sessoes = [Sessao(_primeira, _primeira.Presente()) with { Instante = Inicio.AddMinutes(-1) },
            Sessao(_segunda, _segunda.Presente()) with { Lidas = _segunda.Lidas(resultadoPublicado: true) }];
        Recusas(ConferenciaDeVariasSessoes.Conferir(sessoes, false)).Should().Equal(
            ("sessoes[0]", SessaoDaBancaErrorCodes.AindaNaoComecou),
            ("sessoes[1]", AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado));
    }

    private Result<IReadOnlyList<PresencasConferidas>> Conferir(PresencaPedida primeira, PresencaPedida segunda, bool justificada = false) =>
        ConferenciaDeVariasSessoes.Conferir([Sessao(_primeira, primeira), Sessao(_segunda, segunda)], justificada);

    private static PresencasDeUmaSessao Sessao(PresencasDeTeste cenario, PresencaPedida pedida) =>
        new(cenario.Sessao, new([pedida], false, []), cenario.Lidas(), Inicio);

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result<IReadOnlyList<PresencasConferidas>> resultado) =>
        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code));
}
