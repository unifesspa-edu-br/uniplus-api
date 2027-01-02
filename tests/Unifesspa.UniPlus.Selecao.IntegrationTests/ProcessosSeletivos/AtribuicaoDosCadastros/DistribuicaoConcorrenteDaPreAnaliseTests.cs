namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AtribuicaoNaTransacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.DisputaDeCadastrosDeTeste;

/// <summary>A presidência da pré-análise atribui enquanto outra transação muda o que ela leu. Pessoas fictícias.</summary>
public sealed class DistribuicaoConcorrenteDaPreAnaliseTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Presidente = new("emissor", "presidente-da-pre-analise");
    private static readonly PessoaDaBanca Avaliadora = new("emissor", "pessoa-que-confere");

    [Fact]
    public async Task Atribuir_DesignacaoDeQuemAtribuiRevogadaDuranteAEspera_RecusaSemAtribuir()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarNaPreAnaliseAsync(fixture.CreateDbContext);
        DesignacaoNaBanca presidencia = await cenario.DesignarAsync(Presidente, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocarEnviadoAsync(cenario, numero: 1);

        Result<CadastrosAtribuidosDto> atribuicao = await DisputarAsync(fixture,
            async transacao => (await ApoioDoBloqueioDaBanca.RevogarAsync(
                transacao, cenario.Designacoes, cenario.Banca, presidencia.Id, TimeProvider.System)).IsSuccess.Should().BeTrue(),
            transacao => AtribuirAsync(transacao, cenario, Presidente, destino.Id, convocado.Cadastro));

        atribuicao.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal((null, AtoDaBancaErrorCodes.DesignacaoMudou));
        (await cenario.AtribuicoesAsync(convocado.Cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Atribuir_DoisPedidosComUmaPosicaoLivre_RecusaOSegundoPeloLimite()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarNaPreAnaliseAsync(fixture.CreateDbContext);
        await cenario.DesignarAsync(Presidente, FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca destino = await cenario.DesignarAsync(Avaliadora);
        await PreencherLimiteMenosUmAsync(cenario, destino);
        ConvocadoDaPreAnaliseDeTeste primeiro = await ConvocarEnviadoAsync(cenario, numero: 1000000000);
        ConvocadoDaPreAnaliseDeTeste segundo = await ConvocarEnviadoAsync(cenario, numero: 1000000001);

        Result<CadastrosAtribuidosDto> atribuicao = await DisputarAsync(fixture,
            async transacao => (await AtribuirAsync(transacao, cenario, Presidente, destino.Id, primeiro.Cadastro)).IsSuccess.Should().BeTrue(),
            transacao => AtribuirAsync(transacao, cenario, Presidente, destino.Id, segundo.Cadastro));

        atribuicao.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido);
        (await cenario.AtribuicoesAsync(primeiro.Cadastro, segundo.Cadastro)).Should().ContainSingle().Which.AvaliacaoId.Should().Be(primeiro.Cadastro);
    }

    // O limite por pessoa declarado na banca de pré-análise é cinco.
    private static async Task PreencherLimiteMenosUmAsync(CenarioDeCadastrosDaBanca cenario, DesignacaoNaBanca destino)
    {
        for (int indice = 0; indice < 4; indice++)
        {
            await cenario.NovoCadastroComAsync(destino);
        }
    }

    private static async Task<ConvocadoDaPreAnaliseDeTeste> ConvocarEnviadoAsync(CenarioDeCadastrosDaBanca cenario, int numero)
    {
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(cenario, numero: numero);
        await convocado.EnviarAsync(cenario.Designacoes.Contexto);
        return convocado;
    }
}
