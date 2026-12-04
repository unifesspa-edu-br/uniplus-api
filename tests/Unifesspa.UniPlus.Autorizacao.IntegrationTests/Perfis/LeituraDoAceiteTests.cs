namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Perfis;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;

[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class LeituraDoAceiteTests(AutorizacaoEndpointFixture fixture)
{
    [Fact]
    public async Task Listar_SemVersaoPublicada_NinguemAguarda()
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        IReadOnlyList<ConcessaoAtiva> concessoes = await cenario.LerAsync();
        concessoes.Should().OnlyContain(c => !c.AguardaAceiteDoTermo);
        concessoes.Should().HaveCount(3);
    }

    [Fact]
    public async Task Listar_ComVersaoSemAceite_ApenasProtegidoEGovernancaAguardam()
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        IReadOnlyList<ConcessaoAtiva> concessoes = await cenario.LerAsync();
        concessoes.Single(c => c.PerfilId == cenario.Protegido).AguardaAceiteDoTermo.Should().BeTrue();
        concessoes.Single(c => c.PerfilId == cenario.Governanca).AguardaAceiteDoTermo.Should().BeTrue();
        concessoes.Single(c => c.PerfilId == cenario.Comum).AguardaAceiteDoTermo.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_ComAceiteNoPedidoOuNoUso_NinguemAguarda(bool noPedido)
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.AceitarAsync(noPedido, cenario.Conta, 1);
        (await cenario.LerAsync()).Should().NotBeEmpty().And.OnlyContain(c => !c.AguardaAceiteDoTermo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_ComAceiteDeOutraPessoaOuNumeroMenor_ContinuaPendente(bool outraPessoa)
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.AceitarAsync(false, outraPessoa ? "leandro.viana" : cenario.Conta, outraPessoa ? 1 : 0);
        (await cenario.LerAsync()).Single(c => c.PerfilId == cenario.Protegido).AguardaAceiteDoTermo.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Listar_AceiteDaPrimeiraEVersaoSeguinte_RespeitaExigencia(bool noPedido, bool exige)
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.AceitarAsync(noPedido, cenario.Conta, 1);
        await cenario.PublicarAsync(exige);
        (await cenario.LerAsync()).Single(c => c.PerfilId == cenario.Protegido).AguardaAceiteDoTermo.Should().Be(exige);
    }

    [Fact]
    public async Task Listar_AceiteDaSegundaETerceiraNaoExigente_ContinuaEmDia()
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.PublicarAsync(true);
        await cenario.AceitarAsync(false, cenario.Conta, 2);
        await cenario.PublicarAsync(false);
        (await cenario.LerAsync()).Should().OnlyContain(c => !c.AguardaAceiteDoTermo);
    }

    [Fact]
    public async Task Listar_AceiteDeVersaoPosteriorAExigida_ContinuaEmDia()
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.PublicarAsync(true);
        await cenario.PublicarAsync(false);
        await cenario.AceitarAsync(false, cenario.Conta, 3);
        (await cenario.LerAsync()).Should().OnlyContain(c => !c.AguardaAceiteDoTermo);
    }

    [Fact]
    public async Task Listar_PerfilSuspenso_ContinuaListadoSemPermissoes()
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.SuspenderAsync(cenario.Protegido);
        ConcessaoAtiva concessao = (await cenario.LerAsync()).Single(c => c.PerfilId == cenario.Protegido);
        concessao.Permissoes.Should().BeEmpty();
        concessao.AguardaAceiteDoTermo.Should().BeFalse();
    }

    [Fact]
    public async Task Listar_GovernancaSuspensa_AguardaMesmoSemPermissoes()
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.SuspenderAsync(cenario.Governanca);
        ConcessaoAtiva concessao = (await cenario.LerAsync()).Single(c => c.PerfilId == cenario.Governanca);
        concessao.Permissoes.Should().BeEmpty();
        concessao.AguardaAceiteDoTermo.Should().BeTrue();
    }

    [Fact]
    public async Task Listar_ConcessoesComTermo_ExecutaUmaInstrucao()
    {
        await using CenarioDaLeituraDoAceite cenario = await CenarioDaLeituraDoAceite.CriarAsync(fixture);
        await cenario.PublicarAsync(true);
        await cenario.AceitarAsync(false, cenario.Conta, 1);
        await cenario.PublicarAsync(true);
        using ContagemDasConsultas contagem = new();
        await cenario.LerAsync();
        contagem.Total.Should().Be(1);
    }
}
