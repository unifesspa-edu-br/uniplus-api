namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

[Collection(CascadingCollection.Name)]
public sealed class AtualizarEmailInstitucionalEndpointTests(CascadingFixture fixture)
{
    private const string CodigoDoLimite = "uniplus.selecao.banca.limite_de_consultas_excedido";

    [Fact]
    public async Task Atualizar_ContaDaPessoa_GravaERespondeSemConteudo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        (string conta, Guid portaria, Guid pessoa) = await IncluirAsync(c, host);
        await LimparEmailAsync(c);
        using HttpResponseMessage resposta = await AtualizarAsync(c, host, conta, portaria, pessoa);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await resposta.Content.ReadAsStringAsync()).Should().BeEmpty();
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await EmailGravadoAsync(c)).Should().NotBeNullOrEmpty();
        (await DecifrarAsync((await EmailGravadoAsync(c))!)).Should().Be(PortariaNoHost.EmailInstitucionalDaConta);
    }

    [Fact]
    public async Task Atualizar_ContaDeOutraPessoa_RecusaEPreservaColuna()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        (string conta, Guid portaria, Guid pessoa) = await IncluirAsync(c, host);
        byte[] antes = (await EmailGravadoAsync(c))!;
        host.Contas.Conta = new ContaEncontrada("outro-emissor", "outra-conta", "Pessoa fictícia", PortariaNoHost.EmailInstitucionalDaConta);
        using HttpResponseMessage resposta = await AtualizarAsync(c, host, conta, portaria, pessoa);
        await ConferirRecusasAsync(resposta, "uniplus.selecao.portaria.conta_diferente_da_pessoa");
        (await EmailGravadoAsync(c)).Should().Equal(antes);
    }

    [Fact]
    public async Task Atualizar_ContaSemEmailInstitucional_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        (string conta, Guid portaria, Guid pessoa) = await IncluirAsync(c, host);
        byte[] antes = (await EmailGravadoAsync(c))!;
        host.Contas.Conta = PortariaNoHost.ContaCom("pessoa@externo.test");
        using HttpResponseMessage resposta = await AtualizarAsync(c, host, conta, portaria, pessoa);
        await ConferirRecusasAsync(resposta, "uniplus.selecao.portaria.conta_sem_email_institucional");
        (await EmailGravadoAsync(c)).Should().Equal(antes);
    }

    [Fact]
    public async Task Atualizar_PessoaRetiradaECpfInvalido_DevolveAsDuasRecusas()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        (string conta, Guid portaria, Guid pessoa) = await IncluirAsync(c, host);
        await RetirarAsync(c, portaria, pessoa);
        int buscas = host.Contas.CpfsConsultados.Count;
        using HttpResponseMessage resposta = await AtualizarAsync(c, host, conta, portaria, pessoa, "inválido");
        await ConferirRecusasAsync(resposta, "uniplus.selecao.portaria.pessoa_retirada", "uniplus.cpf.invalido");
        host.Contas.CpfsConsultados.Should().HaveCount(buscas);
    }

    [Fact]
    public async Task Atualizar_SemPermissao_RespondeComoProcessoInexistenteSemBuscar()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        (_, Guid portaria, Guid pessoa) = await IncluirAsync(c, host);
        int buscas = host.Contas.CpfsConsultados.Count;
        string conta = $"sem-permissao-{Guid.NewGuid():N}";
        using HttpResponseMessage negada = await AtualizarAsync(c, host, conta, portaria, pessoa);
        using HttpResponseMessage inexistente = await host.EnviarAsync(HttpMethod.Put, Guid.NewGuid(), Caminho(portaria, pessoa), conta, new { cpf = ConsultaDeContaNoHost.CpfFicticio });
        negada.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(negada.StatusCode);
        JsonNode.Parse(await negada.Content.ReadAsStringAsync())!["type"]!.ToString().Should()
            .Be(JsonNode.Parse(await inexistente.Content.ReadAsStringAsync())!["type"]!.ToString());
        host.Contas.CpfsConsultados.Should().HaveCount(buscas);
    }

    [Fact]
    public async Task Atualizar_DuasVezes_MantemOMesmoEstado()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        (string conta, Guid portaria, Guid pessoa) = await IncluirAsync(c, host);
        await LimparEmailAsync(c);
        using HttpResponseMessage primeira = await AtualizarAsync(c, host, conta, portaria, pessoa);
        byte[] primeiro = (await EmailGravadoAsync(c))!;
        using HttpResponseMessage segunda = await AtualizarAsync(c, host, conta, portaria, pessoa);
        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent);
        segunda.StatusCode.Should().Be(HttpStatusCode.NoContent);
        string endereco = await DecifrarAsync(primeiro);
        endereco.Should().Be(PortariaNoHost.EmailInstitucionalDaConta);
        (await DecifrarAsync((await EmailGravadoAsync(c))!)).Should().Be(endereco);
    }

    [Fact]
    public async Task Atualizar_ComOLimiteAtingido_Responde429SemGravarENemErroNoLog()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        (string conta, Guid portaria, Guid pessoa) = await IncluirAsync(c, host);
        byte[] antes = (await EmailGravadoAsync(c))!;
        int buscas = host.Contas.CpfsConsultados.Count;
        host.Limite.Resultado = new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90.2));
        int marca = host.Registros.Quantidade;

        using HttpResponseMessage resposta = await AtualizarAsync(c, host, conta, portaria, pessoa);

        await ConferirRespostaDeLimiteAtingidoAsync(resposta, host.Registros, marca);
        host.Contas.CpfsConsultados.Should().HaveCount(buscas);
        (await EmailGravadoAsync(c)).Should().Equal(antes);
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarCenarioAsync() => CenarioDeDesignacaoParaAutorizacao.CriarAsync(
        () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);

    private static async Task<(string Conta, Guid Portaria, Guid Pessoa)> IncluirAsync(CenarioDeDesignacaoParaAutorizacao c, PortariaNoHost host)
    {
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, "31/2026", (await c.BancaDaEtapaAsync()).BancaId);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        (Guid Id, string ETag) termo = await host.AbrirTermoAsync(c.ProcessoId, portaria.Id, conta);
        string corpo = await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"portarias/{portaria.Id}/pessoas", conta, PortariaNoHost.PedidoDeInclusao(termo));
        return (conta, portaria.Id, PortariaNoHost.Identificador(corpo));
    }

    private static Task<HttpResponseMessage> AtualizarAsync(CenarioDeDesignacaoParaAutorizacao c, PortariaNoHost host, string conta, Guid portaria, Guid pessoa, string cpf = ConsultaDeContaNoHost.CpfFicticio) =>
        host.EnviarAsync(HttpMethod.Put, c.ProcessoId, Caminho(portaria, pessoa), conta, new { cpf });

    private static string Caminho(Guid portaria, Guid pessoa) => $"portarias/{portaria}/pessoas/{pessoa}/email-institucional";

    private static async Task ConferirRecusasAsync(HttpResponseMessage resposta, params string[] codigos)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        JsonNode.Parse(corpo)!["errors"]!.AsArray().Select(erro => erro!["code"]!.GetValue<string>()).Should().Equal(codigos);
        corpo.Should().NotContain(PortariaNoHost.EmailInstitucionalDaConta);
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

    private static async Task RetirarAsync(CenarioDeDesignacaoParaAutorizacao c, Guid portaria, Guid pessoa)
    {
        c.Contexto.ChangeTracker.Clear();
        PortariaDeDesignacao gravada = await c.Contexto.Set<PortariaDeDesignacao>().Include(p => p.Pessoas).SingleAsync(p => p.Id == portaria);
        gravada.Retirar(pessoa, new("emissor", "autora"), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await c.Contexto.SaveChangesAsync();
    }

    private static async Task LimparEmailAsync(CenarioDeDesignacaoParaAutorizacao c)
    {
        c.Contexto.ChangeTracker.Clear();
        ContatoParaPortariaRecord contato = await c.Contexto.Set<ContatoParaPortariaRecord>().SingleAsync(x => x.ProcessoSeletivoId == c.ProcessoId);
        contato.EmailInstitucionalCifrado = null;
        await c.Contexto.SaveChangesAsync();
    }

    private static async Task<byte[]?> EmailGravadoAsync(CenarioDeDesignacaoParaAutorizacao c) =>
        (await c.Contexto.Set<ContatoParaPortariaRecord>().AsNoTracking().SingleAsync(x => x.ProcessoSeletivoId == c.ProcessoId)).EmailInstitucionalCifrado;

    private async Task<string> DecifrarAsync(byte[] cifrado)
    {
        IUniPlusEncryptionService cifra = fixture.Factory.Services.GetRequiredService<IUniPlusEncryptionService>();
        return Encoding.UTF8.GetString(await cifra.DecryptAsync(SelecaoEncryptionKeys.ContatosAesGcm, cifrado, default));
    }
}
