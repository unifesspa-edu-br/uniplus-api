namespace Unifesspa.UniPlus.Authorization.UnitTests.Decisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;

using static Unifesspa.UniPlus.Authorization.UnitTests.Decisao.CenariosDeDecisao;

public sealed class AceitePendenteNaDecisaoTests
{
    [Fact]
    public async Task Check_ConcessaoVigentePendente_NegaPorAceitePendente()
    {
        CheckResult resultado = await Verificar([Concessao(true)]);
        resultado.Motivo.Should().Be(MotivoNegativa.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact]
    public async Task Check_ConcessaoComumEConcessaoPendente_SelecionaAComum()
    {
        EffectiveGrant comum = Concessao(false);
        CheckResult resultado = await Verificar([Concessao(true), comum]);
        resultado.GrantSelecionado.Should().Be(comum);
    }

    [Fact]
    public async Task Check_ConcessaoPendenteEExpirada_PriorizaPendencia()
    {
        CheckResult resultado = await Verificar([Concessao(true), Concessao(false, Agora)]);
        resultado.Motivo.Should().Be(MotivoNegativa.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact]
    public async Task Check_PendenciaExpirada_RecusaPorExpiracao()
    {
        CheckResult resultado = await Verificar([Concessao(true, Agora)]);
        resultado.Motivo.Should().Be(MotivoNegativa.ConcessaoExpirada);
    }

    [Fact]
    public async Task Check_SemConcessaoAplicavel_RecusaPorAusencia()
    {
        CheckResult resultado = await Verificar([]);
        resultado.Motivo.Should().Be(MotivoNegativa.SemConcessaoAplicavel);
    }

    [Fact]
    public async Task Check_ConcessaoPendenteEmOutraUnidade_NaoRevelaPendencia()
    {
        ConcessaoAtiva gravada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "Perfil", Guid.CreateVersion7(), false, null, [Permissao])
        {
            AguardaAceiteDoTermo = true,
        };
        CheckResult resultado = await Verificar([EffectiveGrant.DaConcessao(Permissao, gravada).Value!]);
        resultado.Motivo.Should().Be(MotivoNegativa.SemConcessaoAplicavel);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void AutorizaEm_ConformeValidadeEAceite_RetornaRegra(bool pendente, bool expirada, bool esperado)
    {
        EffectiveGrant concessao = Concessao(pendente, expirada ? Agora : null);
        concessao.AutorizaEm(Agora).Should().Be(esperado);
    }

    private static EffectiveGrant Concessao(bool pendente, DateTimeOffset? validade = null)
    {
        ConcessaoAtiva gravada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "Perfil", null, true, validade, [Permissao])
        {
            AguardaAceiteDoTermo = pendente,
        };
        return EffectiveGrant.DaConcessao(Permissao, gravada).Value!;
    }

    private static Task<CheckResult> Verificar(EffectiveGrant[] concessoes) =>
        new GrantEfetivoAplicavelCheck().CheckAsync(Sujeito(concessoes: concessoes), Requisito(), Resource(), Requisicao(), default);
}
