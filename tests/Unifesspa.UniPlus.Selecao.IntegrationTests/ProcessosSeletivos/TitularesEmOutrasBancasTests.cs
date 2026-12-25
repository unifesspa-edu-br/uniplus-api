namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>A confirmação confere quem já é titular ou substituta em outra banca paralela (Emenda 13 da ADR-0158).</summary>
public sealed class TitularesEmOutrasBancasTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Obter_PessoaComSubstituicaoEmOutraBanca_DevolveAAtuacaoComoSubstituta()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await cenario.SubstituirAsync(CenarioDeDesignacaoParaAutorizacao.Inicio);
        IReadOnlyList<AtuacaoDeTitularEmBanca> lidas = await LerAsync(cenario, await cenario.BancaDaEtapaAsync());
        lidas.Select(l => (l.Atuacao.Inicio, l.Atuacao.Fim)).Should().Contain(
            (CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(2), (DateTimeOffset?)CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(4)));
    }

    [Fact]
    public async Task Obter_PessoaSoComoTitularEmOutraBanca_DevolveSoATitularidade()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        IReadOnlyList<AtuacaoDeTitularEmBanca> lidas = await LerAsync(cenario, await cenario.BancaDaEtapaAsync());
        lidas.Should().OnlyContain(l => l.Atuacao.BancaId == cenario.Banca.BancaId && l.Atuacao.Inicio == CenarioDeDesignacaoParaAutorizacao.Inicio);
        lidas.Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem atua na banca vem como titular e como substituta, sem as pessoas das outras bancas nem as designações revogadas")]
    public async Task ObterNaBanca_TitularesESubstitutas()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await cenario.SubstituirAsync(CenarioDeDesignacaoParaAutorizacao.Inicio);
        await cenario.DesignarNaEtapaAsync();
        cenario.Presidencia.Revogar(CenarioDeDesignacaoParaAutorizacao.Presidente, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1)).IsSuccess.Should().BeTrue();
        await cenario.Contexto.SaveChangesAsync();

        IReadOnlyList<AtuacaoDeTitularEmBanca> lidas = await new AtuacoesDaPessoaNasBancas(cenario.Contexto)
            .ObterNaBancaAsync(cenario.ProcessoId, cenario.Banca.BancaId, default);

        lidas.Should().OnlyContain(lida => lida.Pessoa.ContaId == "vice" && lida.Atuacao.BancaId == cenario.Banca.BancaId);
        lidas.Select(static lida => lida.Atuacao.Inicio).Should().BeEquivalentTo(
            [CenarioDeDesignacaoParaAutorizacao.Inicio, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(2)]);
    }

    private static Task<IReadOnlyList<AtuacaoDeTitularEmBanca>> LerAsync(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca bancaAtual) =>
        new AtuacoesDaPessoaNasBancas(cenario.Contexto).ObterTitularesEmOutrasBancasAsync(cenario.ProcessoId, bancaAtual.BancaId,
            [CenarioDeDesignacaoParaAutorizacao.Vice], default);
}
