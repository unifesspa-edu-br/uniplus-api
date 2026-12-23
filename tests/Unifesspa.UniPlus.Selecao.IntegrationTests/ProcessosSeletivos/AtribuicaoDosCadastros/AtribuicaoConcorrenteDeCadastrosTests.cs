namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AssuncaoNaTransacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AtribuicaoNaTransacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.DisputaDeCadastrosDeTeste;

/// <summary>A atribuição por quem conduz a banca contra as operações que mudam, ao mesmo tempo, aquilo de que ela depende.</summary>
public sealed class AtribuicaoConcorrenteDeCadastrosTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Presidente = new("emissor", "presidente-da-etapa");
    private static readonly PessoaDaBanca Vice = new("emissor", "vice-da-etapa");
    private static readonly PessoaDaBanca Avaliadora = new("emissor", "avaliadora");
    private static readonly PessoaDaBanca Avaliador = new("emissor", "avaliador");

    [Fact]
    public async Task Atribuir_CadastroQueOutraPessoaEstaAssumindo_RecusaEConservaAAssuncao()
    {
        await using CenarioDeCadastrosDaBanca cenario = await ComQuemConduzAsync();
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        DesignacaoNaBanca quemAssume = await cenario.DesignarAsync(Avaliador);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result<CadastrosAtribuidosDto> atribuicao = await DisputarAsync(fixture,
            async transacao => (await AssumirAsync(transacao, cenario, Avaliador, cadastro)).IsSuccess.Should().BeTrue(),
            transacao => AtribuirAsync(transacao, cenario, Presidente, destino.Id, cadastro));

        ConferirRecusas(atribuicao, ("avaliacaoIds[0]", AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou));
        (await cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle().Which.DesignacaoId.Should().Be(quemAssume.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Assumir_CadastroQueEstaSendoAtribuidoOuRedistribuido_RecusaComoJaAtribuido(bool redistribuido)
    {
        await using CenarioDeCadastrosDaBanca cenario = await ComQuemConduzAsync();
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        await cenario.DesignarAsync(Avaliador);
        Guid cadastro = redistribuido
            ? await cenario.NovoCadastroComAsync(await cenario.DesignarAsync(new("emissor", "avaliadora-afastada")))
            : await cenario.NovoCadastroAsync();

        Result<CadastroAssumidoDto> assuncao = await DisputarAsync(fixture,
            transacao => AtribuirComSucessoAsync(transacao, cenario, Presidente, destino.Id, cadastro),
            transacao => AssumirAsync(transacao, cenario, Avaliador, cadastro));

        assuncao.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida);
        (await cenario.CadastroAsync(cadastro)).DesignacaoId.Should().Be(destino.Id);
    }

    [Fact]
    public async Task Atribuir_DesignacaoDeDestinoRevogadaDuranteAEspera_RecusaSemAtribuir()
    {
        await using CenarioDeCadastrosDaBanca cenario = await ComQuemConduzAsync();
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result<CadastrosAtribuidosDto> atribuicao = await DisputarAsync(fixture,
            transacao => RevogarComSucessoAsync(transacao, cenario, destino.Id),
            transacao => AtribuirAsync(transacao, cenario, Presidente, destino.Id, cadastro));

        ConferirRecusas(atribuicao, ("designacaoId", AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel));
        (await cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Atribuir_DesignacaoDeQuemConduzRevogadaDuranteAEspera_RecusaSemAtribuir()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext);
        DesignacaoNaBanca presidencia = await cenario.DesignarAsync(Presidente, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result<CadastrosAtribuidosDto> atribuicao = await DisputarAsync(fixture,
            transacao => RevogarComSucessoAsync(transacao, cenario, presidencia.Id),
            transacao => AtribuirAsync(transacao, cenario, Presidente, destino.Id, cadastro));

        ConferirRecusas(atribuicao, (null, AtoDaBancaErrorCodes.DesignacaoMudou));
        (await cenario.AtribuicoesAsync(cadastro)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atribuir_PresidenciaEViceNoMesmoCadastro_SoAPrimeiraAtribuicaoVale(bool mesmoDestino)
    {
        await using CenarioDeCadastrosDaBanca cenario = await ComQuemConduzAsync();
        DesignacaoNaBanca primeiroDestino = await cenario.DesignarAsync(Avaliadora);
        DesignacaoNaBanca outroDestino = await cenario.DesignarAsync(Avaliador);
        Guid cadastro = await cenario.NovoCadastroAsync();

        Result<CadastrosAtribuidosDto> segunda = await DisputarAsync(fixture,
            transacao => AtribuirComSucessoAsync(transacao, cenario, Presidente, primeiroDestino.Id, cadastro),
            transacao => AtribuirAsync(transacao, cenario, Vice, mesmoDestino ? primeiroDestino.Id : outroDestino.Id, cadastro));

        string[] codigos = mesmoDestino
            ? [AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou, AvaliacaoDaConvocacaoErrorCodes.JaAtribuida]
            : [AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou];
        ConferirRecusas(segunda, [.. codigos.Select(codigo => ((string?)"avaliacaoIds[0]", codigo))]);
        (await cenario.AtribuicoesAsync(cadastro)).Should().ContainSingle().Which.DesignacaoId.Should().Be(primeiroDestino.Id);
    }

    [Fact]
    public async Task Atribuir_DoisPedidosParaAMesmaPessoaComUmaPosicaoLivre_NaoPassaDoLimite()
    {
        await using CenarioDeCadastrosDaBanca cenario = await ComQuemConduzAsync(limite: 2);
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        Guid anterior = await cenario.NovoCadastroComAsync(destino);
        Guid primeiro = await cenario.NovoCadastroAsync();
        Guid segundo = await cenario.NovoCadastroAsync();

        Result<CadastrosAtribuidosDto> segunda = await DisputarAsync(fixture,
            transacao => AtribuirComSucessoAsync(transacao, cenario, Presidente, destino.Id, primeiro),
            transacao => AtribuirAsync(transacao, cenario, Vice, destino.Id, segundo));

        ConferirRecusas(segunda, (null, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido));
        (await cenario.AtribuicoesAsync(anterior, primeiro, segundo)).Select(a => a.AvaliacaoId).Should().BeEquivalentTo(new[] { anterior, primeiro });
    }

    [Fact]
    public async Task Assumir_UltimaPosicaoLivreQueEstaSendoAtribuidaAPessoa_RecusaPeloLimite()
    {
        await using CenarioDeCadastrosDaBanca cenario = await ComQuemConduzAsync(limite: 2);
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        Guid anterior = await cenario.NovoCadastroComAsync(destino);
        Guid atribuido = await cenario.NovoCadastroAsync();
        Guid escolhido = await cenario.NovoCadastroAsync();

        Result<CadastroAssumidoDto> assuncao = await DisputarAsync(fixture,
            transacao => AtribuirComSucessoAsync(transacao, cenario, Presidente, destino.Id, atribuido),
            transacao => AssumirAsync(transacao, cenario, Avaliadora, escolhido));

        assuncao.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido);
        (await cenario.AtribuicoesAsync(anterior, atribuido, escolhido)).Select(a => a.AvaliacaoId).Should().BeEquivalentTo(new[] { anterior, atribuido });
    }

    [Fact]
    public async Task Atribuir_UltimaPosicaoLivreQueAPessoaEstaAssumindo_RecusaPeloLimite()
    {
        await using CenarioDeCadastrosDaBanca cenario = await ComQuemConduzAsync(limite: 2);
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        Guid anterior = await cenario.NovoCadastroComAsync(destino);
        Guid atribuido = await cenario.NovoCadastroAsync();
        Guid escolhido = await cenario.NovoCadastroAsync();

        Result<CadastrosAtribuidosDto> atribuicao = await DisputarAsync(fixture,
            async transacao => (await AssumirAsync(transacao, cenario, Avaliadora, escolhido)).IsSuccess.Should().BeTrue(),
            transacao => AtribuirAsync(transacao, cenario, Presidente, destino.Id, atribuido));

        ConferirRecusas(atribuicao, (null, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido));
        (await cenario.AtribuicoesAsync(anterior, atribuido, escolhido)).Select(a => a.AvaliacaoId).Should().BeEquivalentTo(new[] { anterior, escolhido });
    }

    private async Task<CenarioDeCadastrosDaBanca> ComQuemConduzAsync(int? limite = null)
    {
        CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarAsync(fixture.CreateDbContext, limite);
        await cenario.DesignarAsync(Presidente, FuncaoNaBanca.Presidencia);
        await cenario.DesignarAsync(Vice, FuncaoNaBanca.VicePresidencia);
        return cenario;
    }

    private static async Task AtribuirComSucessoAsync(TransacaoQueRetemBloqueios transacao, CenarioDeCadastrosDaBanca cenario,
        PessoaDaBanca quemConduz, Guid destino, Guid cadastro) =>
        (await AtribuirAsync(transacao, cenario, quemConduz, destino, cadastro)).IsSuccess.Should().BeTrue();

    private static async Task RevogarComSucessoAsync(TransacaoQueRetemBloqueios transacao, CenarioDeCadastrosDaBanca cenario, Guid designacao) =>
        (await ApoioDoBloqueioDaBanca.RevogarAsync(transacao, cenario.Designacoes, cenario.Banca, designacao, TimeProvider.System))
            .IsSuccess.Should().BeTrue();

    private static void ConferirRecusas(Result<CadastrosAtribuidosDto> resultado, params (string? Campo, string Codigo)[] recusas) =>
        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(recusas);
}
