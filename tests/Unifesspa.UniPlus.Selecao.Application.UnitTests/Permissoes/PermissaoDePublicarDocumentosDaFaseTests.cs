namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class PermissaoDePublicarDocumentosDaFaseTests
{
    [Fact(DisplayName = "A permissão que o outro módulo confere é a mesma do catálogo da Seleção")]
    public void Contrato_EhAPermissaoDoCatalogo()
    {
        PermissaoDePublicarDocumentosDaFase.Requisito.Should()
            .BeEquivalentTo(PermissaoSelecao.DocumentosDaFasePublicar.Requisito, opcoes => opcoes.ComparingByMembers<PermissionRequirement>());
        CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.DocumentosDaFasePublicar).Nome.Should()
            .Be(PermissaoDePublicarDocumentosDaFase.Nome);
    }

    [Fact(DisplayName = "A permissão declara a base legal e segue interna e da unidade: quem já a tem continua com ela")]
    public void Catalogo_ComABaseLegal_NaoMudaOQueLevaANovaAprovacao()
    {
        DefinicaoDePermissao permissao = CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.DocumentosDaFasePublicar);

        permissao.Requisito.BaseLegalPadrao.Should().Be("Lei nº 13.709/2018 (LGPD), art. 7º, III");

        // Só a classificação, o escopo e a reserva à governança entram na linha que o catálogo compara entre implantações.
        (permissao.Requisito.Sensibilidade, permissao.DeUnidade, permissao.ReservadaAGovernanca).Should()
            .Be((ClassificacaoDeProtecao.Interno, true, false));
    }
}
