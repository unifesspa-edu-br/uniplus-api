namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class ComposicaoDaBancaRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ObterParaAlterarComposicaoEmMontagem_BancaDaFase_ConfirmaProcessoEFase()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ComposicaoDaBancaRepository repositorio = new(cenario.Contexto, NSubstitute.Substitute.For<Unifesspa.UniPlus.Infrastructure.Core.Cryptography.IUniPlusEncryptionService>(), Microsoft.Extensions.Options.Options.Create(new TravaDoProcessoOptions()));
        (await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(cenario.ProcessoId, cenario.Banca.FaseId, null, cenario.Banca.BancaId, default)).Should().NotBeNull();
        (await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(Guid.NewGuid(), cenario.Banca.FaseId, null, cenario.Banca.BancaId, default)).Should().BeNull();
        (await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(cenario.ProcessoId, Guid.NewGuid(), null, cenario.Banca.BancaId, default)).Should().BeNull();
    }

    [Fact]
    public async Task ObterParaAlterarComposicaoEmMontagem_BancaDaEtapa_ExigeEtapaEFaseCorretas()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await cenario.DesignarNaEtapaAsync();
        ComposicaoDaBancaRepository repositorio = new(cenario.Contexto, NSubstitute.Substitute.For<Unifesspa.UniPlus.Infrastructure.Core.Cryptography.IUniPlusEncryptionService>(), Microsoft.Extensions.Options.Options.Create(new TravaDoProcessoOptions()));
        (await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(cenario.ProcessoId, banca.FaseId, banca.EtapaId, banca.BancaId, default)).Should().NotBeNull();
        (await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(cenario.ProcessoId, banca.FaseId, Guid.NewGuid(), banca.BancaId, default)).Should().BeNull();
        (await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(cenario.ProcessoId, Guid.NewGuid(), banca.EtapaId, banca.BancaId, default)).Should().BeNull();
    }

    [Fact]
    public async Task ObterParaAlterarComposicaoEmMontagem_GravacaoEmOrdemInversa_OrdenaListasPorCriacaoEId()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (DesignacaoNaBanca nova, SubstituicaoNaBanca[] substituicoes) = await GravarEmOrdemInversaAsync(cenario);

        ComposicaoDaBanca composicao = await CarregarAsync(cenario);

        composicao.Designacoes.Should().HaveCount(3);
        composicao.Designacoes[0].Id.Should().Be(nova.Id, "a designação criada antes vem primeiro");
        composicao.Designacoes.Select(d => d.Id).Should().Equal(
            composicao.Designacoes.OrderBy(d => d.CreatedAt).ThenBy(d => d.Id.ToString(), StringComparer.Ordinal).Select(d => d.Id));
        composicao.Substituicoes.Should().HaveCount(substituicoes.Length);
        composicao.Substituicoes.Select(s => s.Id).Should().Equal(
            composicao.Substituicoes.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id.ToString(), StringComparer.Ordinal).Select(s => s.Id));
    }

    private static async Task<(DesignacaoNaBanca Nova, SubstituicaoNaBanca[] Substituicoes)> GravarEmOrdemInversaAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        DesignacaoNaBanca nova = DesignacaoNaBanca.Criar(cenario.Banca.BancaId, new PessoaDaBanca("emissor", "conta-tecnica"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, CenarioDeDesignacaoParaAutorizacao.Inicio);
        SubstituicaoNaBanca[] substituicoes = CriarSubstituicoes(cenario);
        cenario.Contexto.Add(nova);
        cenario.Contexto.AddRange(substituicoes.Reverse());
        await cenario.Contexto.SaveChangesAsync();
        await AnteciparCriacaoDaNovaAsync(cenario, nova);
        return (nova, substituicoes);
    }

    private static async Task<ComposicaoDaBanca> CarregarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        cenario.Contexto.ChangeTracker.Clear();
        ComposicaoDaBancaRepository repositorio = new(cenario.Contexto, NSubstitute.Substitute.For<Unifesspa.UniPlus.Infrastructure.Core.Cryptography.IUniPlusEncryptionService>(), Microsoft.Extensions.Options.Options.Create(new TravaDoProcessoOptions()));
        return (await repositorio.ObterParaAlterarComposicaoEmMontagemAsync(cenario.ProcessoId, cenario.Banca.FaseId, null, cenario.Banca.BancaId, default))!;
    }

    private static SubstituicaoNaBanca[] CriarSubstituicoes(CenarioDeDesignacaoParaAutorizacao cenario) =>
        [.. Enumerable.Range(0, 3).Select(i => SubstituicaoNaBanca.Criar(cenario.Banca.BancaId,
            cenario.Presidencia.Id, cenario.VicePresidencia.Id,
            PeriodoDaSubstituicao.Criar(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(i * 2d), CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays((i * 2d) + 1)),
            CenarioDeDesignacaoParaAutorizacao.Presidente, TextoSensivelCifrado.Reidratar([1, 2, 3]), CenarioDeDesignacaoParaAutorizacao.Inicio))];

    private static Task<int> AnteciparCriacaoDaNovaAsync(CenarioDeDesignacaoParaAutorizacao cenario, DesignacaoNaBanca nova) =>
        cenario.Contexto.Set<DesignacaoNaBanca>().Where(d => d.Id == nova.Id)
            .ExecuteUpdateAsync(p => p.SetProperty(d => d.CreatedAt, CenarioDeDesignacaoParaAutorizacao.Inicio));
}
