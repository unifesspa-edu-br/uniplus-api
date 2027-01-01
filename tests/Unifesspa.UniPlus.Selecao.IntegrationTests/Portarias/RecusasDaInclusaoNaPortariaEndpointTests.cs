namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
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
    private const string CodigoDoLimite = "uniplus.selecao.banca.limite_de_consultas_excedido";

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

    [Fact(DisplayName = "Com o limite de consultas atingido, a inclusão responde 429 com Retry-After, sem cache, com o código do limite, sem erro no log e nada é gravado")]
    public async Task Incluir_ComOLimiteAtingido_Responde429ComRetryAfter()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await using PortariaNoHost host = new(fixture);
        host.Limite.Resultado = new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90.2));
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, "33/2026", (await c.BancaDaEtapaAsync()).BancaId);
        int marca = host.Registros.Quantidade;

        using HttpResponseMessage resposta = await host.EnviarAsync(
            HttpMethod.Post, c.ProcessoId, $"portarias/{portaria.Id}/pessoas",
            await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId), PortariaNoHost.PedidoDeInclusao(null));

        await ConferirRespostaDeLimiteAtingidoAsync(resposta, host.Registros, marca);
        await ConferirNadaGravadoAsync(host, portaria.Id);
    }

    [Fact(DisplayName = "Repetido com a mesma chave de idempotência depois de o limite ceder, o mesmo pedido é aceito e a pessoa é gravada uma só vez")]
    public async Task Incluir_RepetidoComAMesmaChaveDepoisDoLimite_GravaPessoaUmaVez()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await using PortariaNoHost host = new(fixture);
        host.Limite.Resultado = new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90.2));
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, "34/2026", (await c.BancaDaEtapaAsync()).BancaId);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        (Guid Id, string ETag) termo = await host.AbrirTermoAsync(c.ProcessoId, portaria.Id, conta);
        object pedido = PortariaNoHost.PedidoDeInclusao(termo);
        string chave = Guid.NewGuid().ToString();

        await ConferirRepeticaoComAMesmaChaveAsync(c, host, portaria.Id, conta, pedido, chave);
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portaria.Id)).Pessoas.Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem não tem a permissão de designar recebe 404 na inclusão, sem consulta ao provedor")]
    public async Task Incluir_SemPermissao_Responde404SemConsultarAConta()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await using PortariaNoHost host = new(fixture);

        using HttpResponseMessage resposta = await IncluirAsync(c, host, $"sem-permissao-{Guid.NewGuid():N}");

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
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

    private static async Task ConferirRespostaDeLimiteAtingidoAsync(HttpResponseMessage resposta, ColetorDeRegistros registros, int marca)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, corpo);
        resposta.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(91));
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        JsonNode.Parse(corpo)!["code"]!.GetValue<string>().Should().Be(CodigoDoLimite);
        registros.ConferirSemErroDepoisDe(marca);
    }

    private async Task ConferirNadaGravadoAsync(PortariaNoHost host, Guid portariaId)
    {
        host.Contas.CpfsConsultados.Should().BeEmpty();
        await using UniPlusDbContext contextoNovo = ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString);
        (await ApoioDaPortariaConcorrente.LerAsync(contextoNovo, portariaId)).Pessoas.Should().BeEmpty();
        (await EstadoDaRetificacaoNoBanco.MensagensPendentesQueCitamAsync(fixture.Factory.Services, portariaId))
            .Should().Be(0, "nenhuma mensagem de saída foi gravada por causa do pedido");
    }

    private static async Task ConferirRepeticaoComAMesmaChaveAsync(
        CenarioDeDesignacaoParaAutorizacao c, PortariaNoHost host, Guid portariaId, string conta, object pedido, string chave)
    {
        using HttpResponseMessage primeira = await host.EnviarAsync(
            HttpMethod.Post, c.ProcessoId, $"portarias/{portariaId}/pessoas", conta, pedido, chave);
        primeira.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, await primeira.Content.ReadAsStringAsync());
        host.Limite.Resultado = new ConsultaReservada();
        using HttpResponseMessage segunda = await host.EnviarAsync(
            HttpMethod.Post, c.ProcessoId, $"portarias/{portariaId}/pessoas", conta, pedido, chave);
        segunda.StatusCode.Should().Be(HttpStatusCode.Created, await segunda.Content.ReadAsStringAsync());
    }
}
