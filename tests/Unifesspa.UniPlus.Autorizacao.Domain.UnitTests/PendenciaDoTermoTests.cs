namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class PendenciaDoTermoTests
{
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, false)]
    public void AguardaAceite_CombinacoesDaConcessao_AplicaRegra(bool aceito, bool governanca, bool protegida, bool esperado)
    {
        Cenario cenario = new(aceito, governanca, protegida, false);
        cenario.AguardaAceite().Should().Be(esperado);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    public void AguardaAceite_PerfilSuspenso_ConsideraGovernancaSemPermissoes(bool aceito, bool governanca, bool esperado)
    {
        Cenario cenario = new(aceito, governanca, true, true);
        cenario.AguardaAceite().Should().Be(esperado);
    }

    private sealed record Cenario(bool Aceito, bool Governanca, bool Protegida, bool Suspenso)
    {
        public bool AguardaAceite() => ExigenciaDoTermo.AguardaAceite(
            Aceito, Governanca, Suspenso ? [] : ["teste:permissao:consultar"], new Catalogo(Protegida));
    }

    private sealed class Catalogo(bool protegida) : ICatalogoDePermissoesConsultavel
    {
        public bool Existe(string codigo) => true;
        public bool ReservadaAGovernanca(string codigo) => false;
        public bool DeUnidade(string codigo) => false;
        public ClassificacaoDeProtecao Sensibilidade(string codigo) => protegida ? ClassificacaoDeProtecao.Pessoal : ClassificacaoDeProtecao.Publico;
    }
}
