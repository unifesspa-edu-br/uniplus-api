namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Errors;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using AwesomeAssertions;

using Kernel.Results;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;

public sealed class ItemDeErroDeCampoTests
{
    private static readonly DomainErrorMapping Mapeamento = new(
        StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.documento.tipo_invalido", "Tipo inválido");

    private static readonly FieldError Erro = new("/etapas/0/nome", new DomainError("Documento.TipoInvalido", "O valor deve ser um texto."));

    [Fact(DisplayName = "O item carrega o campo, o código publicado pelo catálogo, a mensagem e o endereço da página do erro")]
    public void De_ErroMapeado_CarregaCampoCodigoMensagemEEndereco()
    {
        ItemDeErroDeCampo item = ItemDeErroDeCampo.De(Erro, new MapeadorDeTeste(("Documento.TipoInvalido", Mapeamento)));

        item.Should().Be(new ItemDeErroDeCampo(
            "/etapas/0/nome",
            "uniplus.selecao.documento.tipo_invalido",
            "O valor deve ser um texto.",
            "https://catalogo.exemplo/uniplus.selecao.documento.tipo_invalido"));
    }

    [Fact(DisplayName = "O código não mapeado cai no código de reserva do catálogo, e o endereço é o da página dele")]
    public void De_ErroNaoMapeado_UsaOCodigoDeReservaEAPaginaDele()
    {
        ItemDeErroDeCampo item = ItemDeErroDeCampo.De(Erro, new MapeadorDeTeste());

        item.Code.Should().Be("uniplus.erro_nao_mapeado");
        item.Type.Should().Be("https://catalogo.exemplo/uniplus.erro_nao_mapeado");
    }

    [Fact(DisplayName = "O erro que não é de campo fica sem campo")]
    public void De_ErroSemCampo_DeixaOCampoNulo()
    {
        FieldError semCampo = new(null, new DomainError("Documento.TipoInvalido", "Mensagem."));

        ItemDeErroDeCampo.De(semCampo, new MapeadorDeTeste()).Field.Should().BeNull();
    }

    public static TheoryData<JsonSerializerOptions> PoliticasDeNomes => new()
    {
        new JsonSerializerOptions(),
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase },
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower },
    };

    [Theory(DisplayName = "Na resposta o item usa field, code, message e type em qualquer política de nomes")]
    [MemberData(nameof(PoliticasDeNomes))]
    public void Serializar_QualquerPoliticaDeNomes_UsaOsNomesFixosDaResposta(JsonSerializerOptions opcoes) =>
        JsonSerializer.Serialize(new ItemDeErroDeCampo("/a", "c", "m", "t"), opcoes).Should().Be("""{"field":"/a","code":"c","message":"m","type":"t"}""");

    [Fact(DisplayName = "Na resposta o item sem campo sai sem a chave field")]
    public void Serializar_ItemSemCampo_OmiteAChaveField() =>
        JsonSerializer.Serialize(new ItemDeErroDeCampo(null, "c", "m", "t")).Should().Be("""{"code":"c","message":"m","type":"t"}""");

    [Fact(DisplayName = "Os identificadores dos itens de lista vão para o item, na ordem do caminho")]
    public void De_ErroComIdentificadores_CarregaOsIdentificadoresNaOrdem()
    {
        FieldError comIdentificadores = Erro with
        {
            Identificadores = [new IdentificadorDoItem("etapas", "e-1"), new IdentificadorDoItem("recursos", "r-2")],
        };

        ItemDeErroDeCampo item = ItemDeErroDeCampo.De(comIdentificadores, new MapeadorDeTeste(("Documento.TipoInvalido", Mapeamento)));

        item.Identificadores.Should().Equal(new IdentificadorDoItemNoFio("etapas", "e-1"), new IdentificadorDoItemNoFio("recursos", "r-2"));
    }

    [Fact(DisplayName = "O erro sem identificadores e o com lista vazia ficam sem identificadores")]
    public void De_ErroSemIdentificadores_DeixaOMembroNulo()
    {
        ItemDeErroDeCampo.De(Erro, new MapeadorDeTeste()).Identificadores.Should().BeNull();
        ItemDeErroDeCampo.De(Erro with { Identificadores = [] }, new MapeadorDeTeste()).Identificadores.Should().BeNull();
    }

    [Theory(DisplayName = "Na resposta os identificadores usam identificadores, lista e identificador em qualquer política de nomes")]
    [MemberData(nameof(PoliticasDeNomes))]
    public void Serializar_ItemComIdentificadores_UsaOsNomesFixosDaResposta(JsonSerializerOptions opcoes) =>
        JsonSerializer.Serialize(
            new ItemDeErroDeCampo("/a", "c", "m", "t", [new IdentificadorDoItemNoFio("fases", "INSCRICAO")]), opcoes)
            .Should().Be("""{"field":"/a","code":"c","message":"m","type":"t","identificadores":[{"lista":"fases","identificador":"INSCRICAO"}]}""");

    [Theory(DisplayName = "posição usa nomes fixos e omite coluna ausente")]
    [MemberData(nameof(PoliticasDeNomes))]
    public void Serializar_Posicao_UsaFormaDoContrato(JsonSerializerOptions opcoes)
    {
        ItemDeErroDeCampo item = ItemDeErroDeCampo.De(Erro with { Posicao = new(12, 3) }, new MapeadorDeTeste());
        JsonSerializer.Serialize(item, opcoes).Should().Contain("\"posicaoNoArquivo\":{\"linha\":12,\"coluna\":3}");
        ItemDeErroDeCampo linha = item with { PosicaoNoArquivo = new(12, null) };
        JsonSerializer.Serialize(linha, opcoes).Should().Contain("\"posicaoNoArquivo\":{\"linha\":12}");
        JsonSerializer.Serialize(item with { PosicaoNoArquivo = null }, opcoes).Should().NotContain("posicaoNoArquivo");
    }

    [Fact(DisplayName = "O erro e o mapeador são obrigatórios")]
    public void De_ArgumentoNulo_Lanca()
    {
        Action semErro = () => ItemDeErroDeCampo.De(null!, new MapeadorDeTeste());
        Action semMapeador = () => ItemDeErroDeCampo.De(Erro, null!);

        semErro.Should().Throw<ArgumentNullException>();
        semMapeador.Should().Throw<ArgumentNullException>();
    }

    private sealed class MapeadorDeTeste(params (string Codigo, DomainErrorMapping Mapeamento)[] entradas) : IDomainErrorMapper
    {
        public bool TryGetMapping(string code, [MaybeNullWhen(false)] out DomainErrorMapping mapping)
        {
            mapping = entradas.Where(entrada => entrada.Codigo == code).Select(entrada => entrada.Mapeamento).FirstOrDefault();
            return mapping is not null;
        }

        public string GetProblemTypeUri(string code) => $"https://catalogo.exemplo/{code}";
    }
}
