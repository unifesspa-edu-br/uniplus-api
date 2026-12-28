namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>As recusas da inclusão na portaria, pela rota: saem juntas, sem o e-mail da conta, e nada é gravado.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RecusasDaInclusaoNaPortariaEndpointTests(CascadingFixture fixture)
{
    private const string EmailDeFora = "maria.ficticia@externo.test";
    private const string Prefixo = "uniplus.selecao.portaria.";

    [Theory(DisplayName = "A inclusão recusada devolve de uma vez tudo o que se corrige")]
    [InlineData(null, false, false, "pessoa_sem_conta,termo_obrigatorio")]
    [InlineData(PortariaNoHost.EmailInstitucionalDaConta, false, false, "termo_obrigatorio")]
    [InlineData(EmailDeFora, true, false, "conta_sem_email_institucional")]
    [InlineData(EmailDeFora, false, true, "telefone_invalido,email_de_contato_invalido,conta_sem_email_institucional,termo_obrigatorio")]
    public async Task Incluir_ComRecusas_SaemJuntas(string? emailDaConta, bool comArquivo, bool contatoInvalido, string codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, "31/2026", (await c.BancaDaEtapaAsync()).BancaId);
        await using PortariaNoHost host = new(fixture);
        host.Contas.Conta = emailDaConta is null ? null : PortariaNoHost.ContaCom(emailDaConta);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);

        object pedido = await PedidoAsync(host, portaria, conta, comArquivo, contatoInvalido);
        using HttpResponseMessage resposta = await host.EnviarAsync(HttpMethod.Post, c.ProcessoId, $"portarias/{portaria.Id}/pessoas", conta, pedido);

        await ConferirRecusaAsync(resposta, codigos);
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portaria.Id)).Pessoas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com o limite de consultas atingido, a inclusão responde 429 com Retry-After e nada é gravado")]
    public async Task Incluir_ComOLimiteAtingido_Responde429ComRetryAfter()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await using PortariaNoHost host = new(fixture);
        host.Limite.Resultado = new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90.2));

        using HttpResponseMessage resposta = await IncluirAsync(c, host, await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId));

        resposta.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(91));
        host.Contas.CpfsConsultados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem não tem a permissão de designar recebe 403 na inclusão, sem consulta ao provedor")]
    public async Task Incluir_SemPermissao_Responde403SemConsultarAConta()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await using PortariaNoHost host = new(fixture);

        using HttpResponseMessage resposta = await IncluirAsync(c, host, $"sem-permissao-{Guid.NewGuid():N}");

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
        host.Contas.CpfsConsultados.Should().BeEmpty();
        host.Limite.Reservas.Should().Be(0);
    }

    private static async Task<HttpResponseMessage> IncluirAsync(CenarioDeDesignacaoParaAutorizacao c, PortariaNoHost host, string conta)
    {
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, "32/2026", (await c.BancaDaEtapaAsync()).BancaId);

        return await host.EnviarAsync(
            HttpMethod.Post, c.ProcessoId, $"portarias/{portaria.Id}/pessoas", conta, PortariaNoHost.PedidoDeInclusao(null));
    }

    private static async Task<object> PedidoAsync(
        PortariaNoHost host, PortariaDeDesignacao portaria, string conta, bool comArquivo, bool contatoInvalido)
    {
        (Guid Id, string ETag)? termo = comArquivo
            ? await host.AbrirTermoAsync(portaria.ProcessoSeletivoId, portaria.Id, conta)
            : null;

        return contatoInvalido
            ? PortariaNoHost.PedidoDeInclusao(termo, telefone: "123", email: "sem-arroba")
            : PortariaNoHost.PedidoDeInclusao(termo);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string codigos)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        JsonNode.Parse(corpo)!["errors"]!.AsArray().Select(erro => erro!["code"]!.GetValue<string>())
            .Should().Equal(codigos.Split(',').Select(codigo => Prefixo + codigo));
        corpo.Should().NotContain(EmailDeFora).And.NotContain(PortariaNoHost.EmailInstitucionalDaConta);
    }
}
