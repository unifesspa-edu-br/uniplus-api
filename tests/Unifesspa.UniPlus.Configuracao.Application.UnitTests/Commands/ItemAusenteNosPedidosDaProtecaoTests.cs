namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O identificador do item omitido ou nulo é recusado como obrigatório na decisão, na manifestação e em cada item da
/// solicitação, junto das demais recusas; o informado vazio segue o caminho do identificador que não existe.
/// </summary>
public sealed class ItemAusenteNosPedidosDaProtecaoTests
{
    private static (string? Campo, string Codigo)[] Recusas(IEnumerable<FieldError> erros) =>
        [.. erros.Select(static e => (e.Field, e.Error.Code))];

    private static DecidirProtecaoDoCatalogoCommand Decisao(string? cadastro, Guid? itemId, string? decisao = "APROVACAO") =>
        new(
            new ItemInformado(cadastro, itemId),
            new DecisaoInformada(decisao),
            new ProtecaoInformada("INTERNO", "CUMPRIMENTO_OBRIGACAO_LEGAL", "Cumprir a obrigação legal."),
            new LeituraInformada(1, 0));

    [Fact(DisplayName = "A decisão sem o identificador do item recusa o campo itemId como obrigatório")]
    public void Decisao_ItemSemIdentificador_RecusaComoObrigatorio() =>
        Recusas(PedidoDeDecisao.Ler(Decisao("TIPO_DOCUMENTO", null)).Errors).Should().Equal(("itemId", CodigosDeValidacao.Obrigatorio));

    [Fact(DisplayName = "A decisão sem identificador, com cadastro e decisão inválidos, devolve as três recusas juntas")]
    public void Decisao_ItemSemIdentificadorEOutrasRecusas_Acumula() =>
        Recusas(PedidoDeDecisao.Ler(Decisao("MODALIDADE", null, decisao: "TALVEZ")).Errors).Should().Equal(
            ("cadastro", ProtecaoDoCatalogoErrorCodes.CadastroInvalido),
            ("itemId", CodigosDeValidacao.Obrigatorio),
            ("decisao", ProtecaoDoCatalogoErrorCodes.DecisaoInvalida));

    [Fact(DisplayName = "O identificador vazio informado na decisão não é recusado como obrigatório: segue para a busca do item")]
    public void Decisao_IdentificadorVazioInformado_NaoERecusadoComoObrigatorio() =>
        PedidoDeDecisao.Ler(Decisao("TIPO_DOCUMENTO", Guid.Empty)).Value!.Item.ItemId.Should().Be(Guid.Empty);

    [Fact(DisplayName = "A manifestação sem o identificador do item e sem o ciclo recusa os dois campos")]
    public void Manifestacao_ItemSemIdentificadorESemCiclo_RecusaOsDois() =>
        Recusas(PedidoDeManifestacao.Ler(new(new ItemInformado("DADO_DO_CANDIDATO", null), null, new ConteudoInformado("RECOMENDA_APROVACAO"))).Errors)
            .Should().Equal(("itemId", CodigosDeValidacao.Obrigatorio), ("ciclo", ProtecaoDoCatalogoErrorCodes.CicloInvalido));

    [Fact(DisplayName = "O item da solicitação sem identificador recusa itens[i].id como obrigatório, na posição dele")]
    public void Solicitacao_ItemSemIdentificador_RecusaNaPosicao()
    {
        ItemParaSolicitarDto?[] itens = [new("TIPO_DOCUMENTO", Guid.NewGuid()), new("DADO_DO_CANDIDATO", null)];

        Recusas(PedidoDeSolicitacao.Ler(itens).Recusas).Should().Equal(("itens[1].id", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "O item da solicitação sem cadastro e sem identificador recusa os dois campos, cada um no seu")]
    public void Solicitacao_ItemSemCadastroESemIdentificador_RecusaOsDois()
    {
        ItemParaSolicitarDto?[] itens = [new(null, null)];

        Recusas(PedidoDeSolicitacao.Ler(itens).Recusas).Should().Equal(
            ("itens[0].cadastro", ProtecaoDoCatalogoErrorCodes.CadastroInvalido),
            ("itens[0].id", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "O item sem identificador não sai da lista dos cadastros pedidos nem impede os outros itens de serem buscados")]
    public void Solicitacao_ItemSemIdentificador_MantemOCadastroEOsOutrosItens()
    {
        Guid tipoId = Guid.NewGuid();
        ItemParaSolicitarDto?[] itens = [new("DADO_DO_CANDIDATO", null), new("TIPO_DOCUMENTO", tipoId)];

        PedidoDeSolicitacao pedido = PedidoDeSolicitacao.Ler(itens);

        pedido.Cadastros.Should().BeEquivalentTo([CadastroDoCatalogo.Fato, CadastroDoCatalogo.TipoDocumento]);
        pedido.Itens.Should().ContainSingle().Which.Item.ItemId.Should().Be(tipoId);
    }

    [Fact(DisplayName = "Vários itens da solicitação sem identificador saem juntos, um por item")]
    public void Solicitacao_VariosItensSemIdentificador_RecusaUmPorItem()
    {
        ItemParaSolicitarDto?[] itens = [new("TIPO_DOCUMENTO", null), new("DADO_DO_CANDIDATO", null)];

        Recusas(PedidoDeSolicitacao.Ler(itens).Recusas).Should().Equal(
            ("itens[0].id", CodigosDeValidacao.Obrigatorio), ("itens[1].id", CodigosDeValidacao.Obrigatorio));
    }
}
