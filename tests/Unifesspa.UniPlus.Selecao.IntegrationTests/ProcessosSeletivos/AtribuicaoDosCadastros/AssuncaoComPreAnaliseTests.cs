namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>A pré-análise configurada e sem ninguém designado não segura o trabalho da banca de análise.</summary>
[Collection(CascadingCollection.Name)]
public sealed class AssuncaoComPreAnaliseTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Assumir_ComPreAnaliseSemNinguemDesignado_AssumeNaBancaDeAnaliseEDeixaOCadastroDaPreAnalise()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, limite: 1, comPreAnalise: true);
        await pessoa.HabilitarPessoaAsync();
        (Guid daAnalise, Guid daPreAnalise) = await pessoa.Cenario.NovaConvocacaoNasDuasBancasAsync();

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(daAnalise));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await pessoa.Cenario.CadastroAsync(daPreAnalise)).DesignacaoId.Should().BeNull();
        (await pessoa.Cenario.AtribuicoesAsync(daPreAnalise)).Should().BeEmpty();
    }
}
