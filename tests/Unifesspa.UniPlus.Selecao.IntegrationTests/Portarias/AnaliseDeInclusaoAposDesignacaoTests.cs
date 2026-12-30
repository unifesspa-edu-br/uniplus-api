namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

[Collection(CascadingCollection.Name)]
public sealed class AnaliseDeInclusaoAposDesignacaoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A designação em outra análise da mesma unidade preserva a análise de inclusão na portaria")]
    public async Task Designar_EmOutraAnaliseDaMesmaUnidade_PreservaAnaliseDeInclusao()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), 3650, comSegundaBancaDeEtapa: true);
        VinculosDaBanca inclusao = await c.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao);
        VinculosDaBanca destino = await c.BancaDaEtapaAsync();
        inclusao.BancaId.Should().NotBe(destino.BancaId);
        PessoaDaPortaria pessoa = await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(
            c.Contexto, c.PortariaId, new("emissor", "pessoa-incluida"), inclusao.BancaId);
        await DesignarAsync(c, destino, pessoa.Id);
        await ConferirNoNovoContextoAsync(c.PortariaId, pessoa.Id, inclusao.BancaId, destino.BancaId);
    }

    private async Task DesignarAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, Guid pessoaId)
    {
        await using PortariaNoHost host = new(fixture);
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        string caminho = $"fases/{banca.FaseId}/etapas/{banca.EtapaId}/bancas/{banca.BancaId}";
        await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"{caminho}/designacoes", conta, new
        {
            pessoaDaPortariaId = pessoaId,
            titularidade = "TITULAR",
            funcao = "PRESIDENCIA",
            vigenteDe = DateTimeOffset.UtcNow,
            vigenteAte = (DateTimeOffset?)null,
        });
        await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, $"{caminho}/designacoes/confirmacao", conta);
    }

    private async Task ConferirNoNovoContextoAsync(Guid portariaId, Guid pessoaId, Guid analiseId, Guid bancaId)
    {
        await using UniPlusDbContext contexto = ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString);
        PessoaDaPortaria pessoa = await contexto.Set<PessoaDaPortaria>().AsNoTracking().SingleAsync(p => p.Id == pessoaId);
        pessoa.AnaliseId.Should().Be(analiseId);
        DesignacaoNaBanca designacao = await contexto.Set<DesignacaoNaBanca>().AsNoTracking().SingleAsync(d => d.BancaId == bancaId);
        designacao.PortariaId.Should().Be(portariaId);
        designacao.Pessoa.Should().BeEquivalentTo(pessoa.Pessoa);
        designacao.DesignadaEm.Should().NotBeNull();
    }
}
