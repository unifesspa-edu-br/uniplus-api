namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

public sealed class PermissoesDasSessoesDasBancasTests
{
    [Fact(DisplayName = "Agendar as sessões exige a banca da etapa na unidade responsável pela fase, sem exigir designação")]
    public void Catalogo_Agendar_ExigeABancaDaEtapaSemDesignacao()
    {
        DefinicaoDePermissao definicao = Conferir(PermissaoSelecao.SessoesDaBancaAgendar, "selecao:sessoes-da-banca:agendar");

        definicao.Requisito.VerificacoesDeContexto.Should().BeEmpty();
    }

    [Fact(DisplayName = "Consultar as sessões exige, além da banca da etapa, a designação vigente nela")]
    public void Catalogo_Consultar_ExigeADesignacaoNaBanca()
    {
        DefinicaoDePermissao definicao = Conferir(PermissaoSelecao.SessoesDaBancaConsultar, "selecao:sessoes-da-banca:consultar");

        definicao.Requisito.VerificacoesDeContexto.Should().Equal(DesignacaoNaBancaCheck.NomeCanonico);
    }

    [Fact(DisplayName = "Conduzir as sessões exige, além da banca da etapa, a condução dela")]
    public void Catalogo_Conduzir_ExigeAConducaoDaBanca()
    {
        DefinicaoDePermissao definicao = Conferir(PermissaoSelecao.SessoesDaBancaConduzir, "selecao:sessoes-da-banca:conduzir");

        definicao.Requisito.VerificacoesDeContexto.Should().Equal(ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao);
    }

    [Fact(DisplayName = "Registrar a presença exige, além da banca da etapa, a condução dela")]
    public void Catalogo_RegistrarPresenca_ExigeAConducaoDaBanca()
    {
        DefinicaoDePermissao definicao = Conferir(PermissaoSelecao.SessoesDaBancaRegistrarPresenca, "selecao:sessoes-da-banca:registrar-presenca");

        definicao.Requisito.VerificacoesDeContexto.Should().Equal(ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao);
        ((int)PermissaoSelecao.SessoesDaBancaRegistrarPresenca).Should().Be(46);
    }

    private static DefinicaoDePermissao Conferir(PermissaoSelecao permissao, string codigo)
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(permissao);
        definicao.Codigo.Should().Be(codigo);
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Sensivel);
        definicao.Requisito.BaseLegalPadrao.Should().Be("Lei nº 13.709/2018 (LGPD), art. 11, II, a");
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId, "processoId",
            CamposDeContexto.FaseId, CamposDeContexto.EtapaId, CamposDeContexto.BancaId);
        definicao.Natureza.Should().Be(NaturezaDoItem.Nenhuma);
        return definicao;
    }
}
