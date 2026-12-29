namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>A banca encerrada não prende a pessoa na portaria, mesmo com a designação dela sem término.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RetiradaComBancaEncerradaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Quem está em banca aberta não sai da portaria; encerrada a banca, sai")]
    public async Task Retirar_DepoisDeEncerradaABanca_Retira()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        (VinculosDaBanca banca, Guid naPortaria) = await PresidenciaNaBancaAsync(c);
        await using PortariaNoHost host = new(fixture);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        string caminho = $"portarias/{c.PortariaId}/pessoas/{naPortaria}";
        using HttpResponseMessage recusa = await host.EnviarAsync(HttpMethod.Delete, c.ProcessoId, caminho, conta);
        await EncerrarAsync(c, banca);
        using HttpResponseMessage retirada = await host.EnviarAsync(HttpMethod.Delete, c.ProcessoId, caminho, conta);

        recusa.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await recusa.Content.ReadAsStringAsync());
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent, await retirada.Content.ReadAsStringAsync());
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, c.PortariaId)).Pessoas.Single(p => p.Id == naPortaria)
            .Retirada.Should().BeTrue();
    }

    [Fact(DisplayName = "Quem ficou em montagem na banca encerrada sai da portaria e continua registrado nela")]
    public async Task Retirar_EmMontagemNaBancaEncerrada_MarcaARetirada()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        Guid naPortaria = await IncluirPessoaEmMontagemAsync(c, banca);
        await EncerrarAsync(c, banca);
        await using PortariaNoHost host = new(fixture);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);

        using HttpResponseMessage retirada = await host.EnviarAsync(HttpMethod.Delete, c.ProcessoId, $"portarias/{c.PortariaId}/pessoas/{naPortaria}", conta);

        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent, await retirada.Content.ReadAsStringAsync());
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, c.PortariaId)).Pessoas.Single(p => p.Id == naPortaria)
            .Retirada.Should().BeTrue();
    }

    private static async Task<Guid> IncluirPessoaEmMontagemAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca)
    {
        PessoaDaBanca pessoa = new("emissor", "montagem-da-encerrada");
        Guid naPortaria = (await c.IncluirNaPortariaAsync(pessoa, banca.BancaId)).Id;
        DesignacaoNaBanca linha = CenarioDeDesignacaoEmBanca.NovaDesignacao(banca.BancaId, FuncaoNaBanca.Integrante, pessoa, DateTimeOffset.UtcNow.AddDays(-1));
        linha.EscolhidaNaPortaria(c.PortariaId);
        c.Contexto.Add(linha);
        await c.Contexto.SaveChangesAsync();
        return naPortaria;
    }

    private static async Task<(VinculosDaBanca Banca, Guid NaPortaria)> PresidenciaNaBancaAsync(CenarioDeDesignacaoParaAutorizacao c)
    {
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        PessoaDaBanca pessoa = new("emissor", "presidencia-da-encerrada");
        await c.DesignarAsync(banca, pessoa, FuncaoNaBanca.Presidencia);
        return (banca, (await c.IncluirNaPortariaAsync(pessoa)).Id);
    }

    private static async Task EncerrarAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca)
    {
        IdentidadeDaBanca identidade = await c.Contexto.Set<IdentidadeDaBanca>().SingleAsync(b => b.Id == banca.BancaId);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Encerrar(CenarioDeDesignacaoParaAutorizacao.Presidente, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        c.Contexto.Add(cadastro);
        await c.Contexto.SaveChangesAsync();
    }
}
