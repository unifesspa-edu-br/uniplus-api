namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class ExigenciaDoTermoTests
{
    [Theory]
    [InlineData(ClassificacaoDeProtecao.Publico, false)]
    [InlineData(ClassificacaoDeProtecao.Interno, false)]
    [InlineData(ClassificacaoDeProtecao.Pessoal, true)]
    [InlineData(ClassificacaoDeProtecao.Identificador, true)]
    [InlineData(ClassificacaoDeProtecao.Sensivel, true)]
    public void DasPermissoes_EPerfilProtegido_UsamAMesmaClassificacao(ClassificacaoDeProtecao classificacao, bool exige)
    {
        Perfil perfil = ApoioDoPedido.PerfilComum();
        ICatalogoDePermissoesConsultavel catalogo = new Catalogo(classificacao);
        ExigenciaDoTermo.DasPermissoes(perfil.ComposicaoEmVigor, catalogo).Should().Be(exige);
        perfil.Protegido(catalogo).Should().Be(exige);
    }

    [Fact]
    public void DasPermissoes_SemPermissoes_NaoExige()
    {
        ExigenciaDoTermo.DasPermissoes([], ApoioDoPedido.Catalogo).Should().BeFalse();
    }

    [Fact]
    public void Do_PerfilDeGovernanca_ExigeMesmoSemPermissoesProtegidas()
    {
        Perfil perfil = Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos);
        perfil.Protegido(ApoioDoPedido.Catalogo).Should().BeFalse();
        ExigenciaDoTermo.Do(perfil, ApoioDoPedido.Catalogo).Should().BeTrue();
    }
    private sealed class Catalogo(ClassificacaoDeProtecao classificacao) : ICatalogoDePermissoesConsultavel
    {
        public bool Existe(string codigo) => true;
        public bool ReservadaAGovernanca(string codigo) => false;
        public bool DeUnidade(string codigo) => false;
        public ClassificacaoDeProtecao Sensibilidade(string codigo) => classificacao;
    }
}
