namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public sealed class GravacaoDoEncaminhamentoTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();

    [Fact]
    public async Task GravarEncaminhamentoAsync_ChaveDoNumero_DevolveJaEncaminhadoEDescarta()
    {
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(Violacao(IJulgamentosDeRecurso.ChaveDoNumeroDoEncaminhamento));
        Result resultado = await _cenario.Gravacao().GravarEncaminhamentoAsync(_cenario.Julgamento, CancellationToken.None);
        resultado.Error.Should().Be(JulgamentoDeRecursoErrors.JaEncaminhado());
        _cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task GravarEncaminhamentoAsync_Concorrencia_DevolveConflitoEDescarta()
    {
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());
        Result resultado = await _cenario.Gravacao().GravarEncaminhamentoAsync(_cenario.Julgamento, CancellationToken.None);
        resultado.Error.Should().Be(GravacaoDoJulgamento.Conflito());
        _cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task GravarEncaminhamentoAsync_OutraChave_Propaga()
    {
        DbUpdateException falha = Violacao("outra_chave");
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(falha);
        Func<Task> gravar = async () => await _cenario.Gravacao().GravarEncaminhamentoAsync(_cenario.Julgamento, CancellationToken.None);
        (await gravar.Should().ThrowAsync<DbUpdateException>()).Which.Should().BeSameAs(falha);
        _cenario.UnidadeDeTrabalho.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    private static DbUpdateException Violacao(string chave) => new("Erro ao gravar.",
        new PostgresException("Erro ao gravar.", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: chave));
}
