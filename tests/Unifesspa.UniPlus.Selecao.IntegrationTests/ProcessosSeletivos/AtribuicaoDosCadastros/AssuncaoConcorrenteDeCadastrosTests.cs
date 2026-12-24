namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AssuncaoNaTransacaoDeTeste;

/// <summary>
/// Duas operações sobre a mesma banca, cada uma na sua transação: a segunda só decide depois que a primeira confirma, e decide pelo que ela
/// deixou gravado.
/// </summary>
public sealed class AssuncaoConcorrenteDeCadastrosTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Avaliadora = new("emissor", "avaliadora");
    private static readonly PessoaDaBanca Avaliador = new("emissor", "avaliador");

    [Fact]
    public async Task Assumir_DuasPessoasNoMesmoCadastro_SoAPrimeiraFicaComEle()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext);
        DesignacaoNaBanca primeira = await cenario.DesignarAsync(Avaliadora);
        await cenario.DesignarAsync(Avaliador);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result<CadastroAssumidoDto> segunda = await DisputarAsync(
            transacao => AssumirComSucessoAsync(transacao, cenario, Avaliadora, cadastro),
            transacao => AssumirAsync(transacao, cenario, Avaliador, cadastro));

        segunda.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida);
        (await cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle().Which.DesignacaoId.Should().Be(primeira.Id);
    }

    [Fact]
    public async Task Assumir_MesmaPessoaEmDoisCadastrosComUmaPosicaoLivre_NaoPassaDoLimite()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext, limite: 2);
        Guid anterior = await cenario.NovoCadastroComAsync(await cenario.DesignarAsync(Avaliadora));
        Guid primeiro = await cenario.NovoCadastroAsync();
        Guid segundo = await cenario.NovoCadastroAsync();

        Result<CadastroAssumidoDto> segunda = await DisputarAsync(
            transacao => AssumirComSucessoAsync(transacao, cenario, Avaliadora, primeiro),
            transacao => AssumirAsync(transacao, cenario, Avaliadora, segundo));

        segunda.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido);
        (await cenario.AtribuicoesAsync(anterior, primeiro, segundo)).Select(a => a.AvaliacaoId).Should().BeEquivalentTo(new[] { anterior, primeiro });
    }

    [Fact]
    public async Task Assumir_DesignacaoRevogadaDuranteAEspera_RecusaSemAtribuir()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext);
        DesignacaoNaBanca designacao = await cenario.DesignarAsync(Avaliadora);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result<CadastroAssumidoDto> assuncao = await DisputarAsync(
            async transacao => (await RevogarNaBancaAsync(transacao, cenario, designacao)).IsSuccess.Should().BeTrue(),
            transacao => AssumirAsync(transacao, cenario, Avaliadora, cadastro));

        assuncao.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);
        (await cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Revogar_PessoaQueEstaAssumindo_EsperaAAssuncaoTerminar()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext);
        DesignacaoNaBanca designacao = await cenario.DesignarAsync(Avaliadora);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result revogacao = await DisputarAsync(
            transacao => AssumirComSucessoAsync(transacao, cenario, Avaliadora, cadastro),
            transacao => RevogarNaBancaAsync(transacao, cenario, designacao));

        revogacao.IsSuccess.Should().BeTrue();
        (await cenario.CadastroAsync(cadastro)).DesignacaoId.Should().Be(designacao.Id);
    }

    [Fact]
    public async Task Assumir_EnvioAdiadoDuranteAEspera_RecusaPeloPrazoNovo()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext);
        await cenario.DesignarAsync(Avaliadora);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result<CadastroAssumidoDto> assuncao = await DisputarAsync(
            transacao => AdiarOEnvioAsync(transacao, cenario),
            transacao => AssumirAsync(transacao, cenario, Avaliadora, cadastro));

        assuncao.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento);
        (await cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task AdiarOEnvio_PessoaQueEstaAssumindo_EsperaAAssuncaoTerminar()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext);
        DesignacaoNaBanca designacao = await cenario.DesignarAsync(Avaliadora);
        Guid cadastro = await cenario.NovoCadastroAsync();

        int adiadas = await DisputarAsync(
            transacao => AssumirComSucessoAsync(transacao, cenario, Avaliadora, cadastro),
            transacao => AdiarOEnvioAsync(transacao, cenario));

        adiadas.Should().Be(1);
        (await cenario.CadastroAsync(cadastro)).DesignacaoId.Should().Be(designacao.Id);
    }

    // A mesma trava e a mesma mudança do adiamento da chamada.
    private static async Task<int> AdiarOEnvioAsync(TransacaoQueRetemBloqueios transacao, CenarioDeCadastrosDaBanca cenario)
    {
        await ProcessoSeletivoRepositoryDeTeste.Criar(transacao.Contexto, Espera).TravarAsync(cenario.ProcessoId);
        DateTimeOffset fim = DateTimeOffset.UtcNow.AddDays(3);
        return await transacao.Contexto.Database.ExecuteSqlAsync(
            $"UPDATE ingresso.chamadas SET fim_do_envio = {fim} WHERE processo_seletivo_id = {cenario.ProcessoId}");
    }

    private static async Task AssumirComSucessoAsync(
        TransacaoQueRetemBloqueios transacao, CenarioDeCadastrosDaBanca cenario, PessoaDaBanca pessoa, Guid cadastro) =>
        (await AssumirAsync(transacao, cenario, pessoa, cadastro)).IsSuccess.Should().BeTrue();

    private static Task<Result> RevogarNaBancaAsync(
        TransacaoQueRetemBloqueios transacao, CenarioDeCadastrosDaBanca cenario, DesignacaoNaBanca designacao) =>
        RevogarAsync(transacao, cenario.Designacoes, cenario.Banca, designacao.Id, TimeProvider.System);

    private Task<T> DisputarAsync<T>(Func<TransacaoQueRetemBloqueios, Task> primeira, Func<TransacaoQueRetemBloqueios, Task<T>> segunda) =>
        DisputaDeCadastrosDeTeste.DisputarAsync(fixture, primeira, segunda);
}
