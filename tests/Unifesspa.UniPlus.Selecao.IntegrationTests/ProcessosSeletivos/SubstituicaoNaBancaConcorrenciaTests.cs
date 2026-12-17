namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class SubstituicaoNaBancaConcorrenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const int RepeticoesPadrao = 20;

    [Theory]
    [InlineData(5, 7)]
    [InlineData(4, 6)]
    public async Task Registrar_PeriodosSemSobreposicao_AmbasGravam(int inicio, int fim) => await ExecutarAsync(inicio, fim, false);

    [Fact]
    public async Task Registrar_PeriodosSobrepostosRepetidos_UmaGravaEOutraRecebePeriodoSobrepostoSemImpasse()
    {
        string? valor = Environment.GetEnvironmentVariable("UNIPLUS_REPETICOES_DA_SUBSTITUICAO");
        int repeticoes = valor is null ? RepeticoesPadrao : int.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < repeticoes; i++) { await ExecutarAsync(2, 4, true); }
    }

    private async Task ExecutarAsync(int inicio, int fim, bool sobrepostos)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        IUniPlusEncryptionService cifra = Cifra();
        IVerificadorDeAcesso acesso = CriarAcessoSincronizado();
        RegistrarSubstituicaoNaBancaCommand comando1 = Comando(cenario, 2, 4);
        RegistrarSubstituicaoNaBancaCommand comando2 = Comando(cenario, inicio, fim);
        Result<Guid>[] resultados = await Task.WhenAll(RegistrarAsync(primeira, cifra, acesso, comando1),
            RegistrarAsync(segunda, cifra, acesso, comando2));
        resultados.Count(r => r.IsSuccess).Should().Be(sobrepostos ? 1 : 2);
        if (sobrepostos) { resultados.Single(r => r.IsFailure).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PeriodoSobreposto); }
        (await cenario.SubstituicoesDaBancaAsync(cenario.Banca.BancaId)).Should().Be(sobrepostos ? 1 : 2);
    }

    private static IVerificadorDeAcesso CriarAcessoSincronizado()
    {
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        TaskCompletionSource prontas = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int quantidade = 0;
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(async _ =>
        {
            if (Interlocked.Increment(ref quantidade) == 2) { prontas.SetResult(); }
            await prontas.Task.WaitAsync(TimeSpan.FromSeconds(20));
            return ResultadoDoAcesso.Permitido;
        });
        return acesso;
    }

    private static async Task<Result<Guid>> RegistrarAsync(TransacaoQueRetemBloqueios transacao, IUniPlusEncryptionService cifra,
        IVerificadorDeAcesso acesso, RegistrarSubstituicaoNaBancaCommand comando)
    {
        Result<Guid> resultado = await MontarRegistro(transacao, comando, cifra, acesso).Handle(comando, default);
        if (resultado.IsSuccess) { await transacao.ConfirmarAsync(); }
        return resultado;
    }

    private static RegistrarSubstituicaoNaBancaCommand Comando(CenarioDeDesignacaoParaAutorizacao cenario, int inicio, int fim) =>
        new(cenario.ProcessoId, cenario.Banca.FaseId, null, cenario.Banca.BancaId, cenario.Presidencia.Id,
            new(cenario.VicePresidencia.Id, null), new(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(inicio),
                CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(fim), "motivo"));

}
