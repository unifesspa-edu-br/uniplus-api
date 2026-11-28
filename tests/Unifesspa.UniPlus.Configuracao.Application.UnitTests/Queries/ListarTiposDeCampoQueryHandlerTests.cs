namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class ListarTiposDeCampoQueryHandlerTests
{
    [Fact(DisplayName = "O vocabulário lista os oito tipos de campo na ordem de declaração do enum")]
    public void Handle_DevolveOsCodigosNaOrdemDoEnum()
    {
        IReadOnlyList<CodigoComRotulo<TipoDeCampo>> itens = ListarTiposDeCampoQueryHandler.Handle(new ListarTiposDeCampoQuery());

        itens.Select(static item => item.Codigo).Should().Equal(
            "NUMERO", "SIM_OU_NAO", "ESCOLHA_UNICA", "ESCOLHA_MULTIPLA", "TEXTO", "DATA", "ENDERECO", "MUNICIPIO");
    }

    [Fact(DisplayName = "Cada código do vocabulário recebe o rótulo declarado no catálogo do enum")]
    public void Handle_CadaCodigoRecebeORotuloDoCatalogo()
    {
        IReadOnlyList<CodigoComRotulo<TipoDeCampo>> itens = ListarTiposDeCampoQueryHandler.Handle(new ListarTiposDeCampoQuery());

        itens.Should().AllSatisfy(static item =>
        {
            CatalogoDe<TipoDeCampo>.TentarObter(item.Codigo, out TipoDeCampo tipo).Should().BeTrue();
            item.Rotulo.Should().NotBeNullOrWhiteSpace().And.Be(CodigoComRotulo<TipoDeCampo>.De(tipo).Rotulo);
        });
    }
}
