namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>Pelas rotas, do cadastro da portaria à confirmação da composição da banca com a pessoa incluída nela.</summary>
[Collection(CascadingCollection.Name)]
public sealed class DoTermoAComposicaoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A pessoa incluída na portaria com o termo verificado compõe a banca, que é confirmada")]
    public async Task Incluir_ComTermoVerificado_ComposicaoConfirmada()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);

        (VinculosDaBanca banca, Guid portaria, _) = await ComporEConfirmarAsync(host, c, conta);

        DesignacaoNaBanca designacao = (await c.DesignacoesDaBancaAsync(banca.BancaId)).Should().ContainSingle().Subject;
        designacao.PortariaId.Should().Be(portaria);
        designacao.DesignadaEm.Should().NotBeNull();
    }

    [Fact(DisplayName = "Quem foi retirado depois de designação confirmada volta à portaria com um termo novo")]
    public async Task Incluir_RetiradoDepoisDeDesignacaoConfirmada_Aceito()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        (VinculosDaBanca banca, Guid portaria, Guid pessoa) = await ComporEConfirmarAsync(host, c, conta);
        await RevogarERetirarAsync(host, c, banca, (portaria, pessoa), conta);

        (Guid Id, string ETag) novo = await host.AbrirTermoAsync(c.ProcessoId, portaria, conta);
        await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"portarias/{portaria}/pessoas", conta, PortariaNoHost.PedidoDeInclusao(novo));

        PessoaDaPortaria gravada = (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portaria)).Pessoas.Should().ContainSingle().Subject;
        gravada.Id.Should().Be(pessoa);
        gravada.TermoId.Should().Be(novo.Id);
        gravada.Retirada.Should().BeFalse();
    }

    [Fact(DisplayName = "A composição mostra a portaria da designação, com a pessoa também em outra portaria do processo")]
    public async Task Consultar_PessoaEmDuasPortarias_MostraADaDesignacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using PortariaNoHost host = new(fixture);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        (VinculosDaBanca banca, Guid portaria, Guid pessoa) = await ComporEConfirmarAsync(host, c, conta);
        await IncluirEmOutraPortariaAsync(host, c, banca, conta);

        using JsonDocument composicao = JsonDocument.Parse(
            await host.ExigirAsync(HttpMethod.Get, c.ProcessoId, $"{CaminhoDa(banca)}/composicao", conta));

        JsonElement linha = composicao.RootElement.GetProperty("designacoes").EnumerateArray().Should().ContainSingle().Subject;
        linha.GetProperty("portaria").GetString().Should().Be("30/2026");
        linha.GetProperty("portariaId").GetGuid().Should().Be(portaria);
        linha.GetProperty("pessoaDaPortariaId").GetGuid().Should().Be(pessoa);
    }

    // Sem arquivo no pedido: o termo verificado na primeira portaria é aproveitado.
    private static async Task IncluirEmOutraPortariaAsync(
        PortariaNoHost host, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, string conta)
    {
        Guid outra = PortariaNoHost.Identificador(await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, "portarias", conta, new
        {
            numero = "32/2026",
            data = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1),
            analises = new[] { banca.BancaId },
        }));
        await host.ExigirAsync(
            HttpMethod.Post, c.ProcessoId, $"portarias/{outra}/pessoas", conta, PortariaNoHost.PedidoDeInclusao(termo: null));
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarCenarioAsync() => CenarioDeDesignacaoParaAutorizacao.CriarAsync(
        () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);

    private static async Task<(VinculosDaBanca Banca, Guid Portaria, Guid Pessoa)> ComporEConfirmarAsync(
        PortariaNoHost host, CenarioDeDesignacaoParaAutorizacao c, string conta)
    {
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        (Guid portaria, Guid pessoa) = await IncluirNaPortariaNovaAsync(host, c, banca, conta);
        string caminho = CaminhoDa(banca);
        await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"{caminho}/designacoes", conta, new
        {
            pessoaDaPortariaId = pessoa,
            titularidade = "TITULAR",
            funcao = "PRESIDENCIA",
            vigenteDe = DateTimeOffset.UtcNow,
            vigenteAte = (DateTimeOffset?)null,
        });
        await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"{caminho}/designacoes/confirmacao", conta);

        return (banca, portaria, pessoa);
    }

    private static async Task<(Guid Portaria, Guid Pessoa)> IncluirNaPortariaNovaAsync(
        PortariaNoHost host, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, string conta)
    {
        Guid portaria = PortariaNoHost.Identificador(await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, "portarias", conta, new
        {
            numero = "30/2026",
            data = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1),
            analises = new[] { banca.BancaId },
        }));
        (Guid Id, string ETag) termo = await host.AbrirTermoAsync(c.ProcessoId, portaria, conta);
        Guid pessoa = PortariaNoHost.Identificador(await host.ExigirAsync(
            HttpMethod.Post, c.ProcessoId, $"portarias/{portaria}/pessoas", conta, PortariaNoHost.PedidoDeInclusao(termo)));
        await host.VerificarTermoAsync(termo.Id);

        return (portaria, pessoa);
    }

    private static async Task RevogarERetirarAsync(PortariaNoHost host, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca,
        (Guid Portaria, Guid Pessoa) incluida, string conta)
    {
        Guid designacao = (await c.DesignacoesDaBancaAsync(banca.BancaId)).Single().Id;
        await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"{CaminhoDa(banca)}/designacoes/{designacao}/revogacao", conta);
        await host.ExigirAsync(
            HttpMethod.Delete, c.ProcessoId, $"portarias/{incluida.Portaria}/pessoas/{incluida.Pessoa}", conta);
    }

    private static string CaminhoDa(VinculosDaBanca banca) => $"fases/{banca.FaseId}/etapas/{banca.EtapaId}/bancas/{banca.BancaId}";
}
