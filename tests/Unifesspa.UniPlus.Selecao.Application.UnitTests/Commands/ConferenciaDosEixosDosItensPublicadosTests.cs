namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

public sealed class ConferenciaDosEixosDosItensPublicadosTests
{
    [Theory(DisplayName = "Item e campo já coletados recusam a troca do tipo ou da proteção, identificando dado, eixo e saída")]
    [InlineData(false, "tipo de campo")]
    [InlineData(false, "classificação de proteção")]
    [InlineData(true, "tipo de campo")]
    [InlineData(true, "classificação de proteção")]
    public void Conferir_ItemOuCampoComEixoTrocado_Recusa(bool campo, string eixo)
    {
        DadosDasVersoesPublicadas publicadas = PublicadasNoLugar(campo, Coletado());
        DadoColetado trocado = eixo == "tipo de campo" ? Coletado(TipoDeCampo.Numero) : Coletado(classificacao: "IDENTIFICADOR");
        string caminho = campo ? "formularios[0].grupos[0].subitens[0]" : "formularios[0].itens[0]";

        IReadOnlyList<FieldError> causas = Conferir(publicadas, [new(trocado, caminho)]);

        FieldError causa = causas.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be(CodigoDaRecusaDoEixoAlterado);
        causa.Error.Message.Should().Contain(Dado).And.Contain(eixo).And.Contain("processo novo");
        causa.Field.Should().Be(caminho);
    }

    [Fact(DisplayName = "Trocar juntos o rótulo e a ajuda do item coletado mantém os eixos e é aceito")]
    public void Conferir_RotuloEAjudaAlterados_NaoRecusa()
    {
        DadoColetado publicado = Coletado(ajuda: "Ajuda original");
        DadoColetado atual = Coletado(rotulo: "Outro rótulo", ajuda: "Outra ajuda");
        DadosDasVersoesPublicadas publicadas = Publicadas([publicado]);

        Conferir(publicadas, [new(atual, "formularios[0].itens[0]")]).Should().BeEmpty();

        atual.Rotulo.Should().NotBe(publicado.Rotulo);
        atual.Ajuda.Should().NotBe(publicado.Ajuda);
    }

    [Fact(DisplayName = "O dado ainda não coletado entra com tipo e proteção diferentes dos dados publicados")]
    public void Conferir_DadoNovoComOutrosEixos_NaoRecusa()
    {
        DadosDasVersoesPublicadas publicadas = Publicadas([Coletado()]);
        DadoColetado novo = Coletado(TipoDeCampo.Numero, "IDENTIFICADOR", dado: DadoNovo);

        publicadas.EixosDosItens.Should().NotContainKey(novo.DadoCodigo);
        Conferir(publicadas, [new(Coletado(), "formularios[0].itens[0]"), new(novo, "formularios[0].itens[1]")]).Should().BeEmpty();
    }

    [Fact(DisplayName = "A comparação com o envelope publicado identifica o item e o tipo trocado")]
    public void Conferir_ItemDivergenteDoEnvelope_RecusaComCodigoECaminho()
    {
        DadosDasVersoesPublicadas publicadas = Publicadas([Item(TipoDeCampo.Data)]);

        IReadOnlyList<FieldError> causas = Conferir(publicadas, [new(Item(TipoDeCampo.SimOuNao), "formularios[0].itens[3]")]);

        FieldError causa = causas.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be(CodigoDaRecusaDoEixoAlterado);
        causa.Error.Message.Should().Contain(Dado).And.Contain("tipo de campo");
        causa.Field.Should().Be("formularios[0].itens[3]");
    }

    [Fact(DisplayName = "A comparação aceita os mesmos eixos e um dado novo")]
    public void Conferir_MesmosEixosEDadoNovo_NaoRecusa()
    {
        DadosDasVersoesPublicadas publicadas = Publicadas([Item(TipoDeCampo.SimOuNao)]);

        Conferir(publicadas, [new(Item(TipoDeCampo.SimOuNao), "formularios[0].itens[0]"), new(ItemNovo(), "formularios[0].itens[1]")])
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "O campo de grupo é comparado contra o que o grupo publicou")]
    public void Conferir_CampoDeGrupoDivergente_RecusaNoCampo()
    {
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("GRUPO", 0)
            .ComRotulo("Grupo")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(Item(TipoDeCampo.Data))
            .Construir();
        DadosDasVersoesPublicadas publicadas = VersoesPublicadasDeTeste.SemEixosCongelados([VersoesPublicadasDeTeste.Versao([], [], [grupo])]);

        IReadOnlyList<FieldError> causas = Conferir(publicadas, [new(Item(TipoDeCampo.SimOuNao), "formularios[0].grupos[0].subitens[2]")]);

        causas.Should().ContainSingle().Which.Field.Should().Be("formularios[0].grupos[0].subitens[2]");
        causas[0].Error.Code.Should().Be(CodigoDaRecusaDoEixoAlterado);
    }

    [Fact(DisplayName = "Versões distintas geram uma recusa por ocorrência na ordem recebida de cada formulário")]
    public void Conferir_VariasOcorrenciasEVersoes_ConservaOrdemECaminhos()
    {
        DadosDasVersoesPublicadas publicadas = Publicadas([Item(TipoDeCampo.Data)], [Item(TipoDeCampo.SimOuNao)]);
        string[] caminhos = ["formularios[2].itens[9]", "formularios[2].grupos[1].subitens[4]", "formularios[0].itens[3]"];

        IReadOnlyList<FieldError> causas = Conferir(publicadas, caminhos.Select(caminho => new ItemNoDocumento(Item(TipoDeCampo.SimOuNao), caminho)));

        causas.Select(static c => c.Field).Should().Equal(caminhos);
        causas.Select(static c => c.Error.Code).Should().AllBe(CodigoDaRecusaDoEixoAlterado);
    }

    private static IReadOnlyList<FieldError> Conferir(DadosDasVersoesPublicadas publicadas, IEnumerable<ItemNoDocumento> itens) =>
        ConferenciaDosEixosDosDadosColetados.Conferir(publicadas, itens, null, []);

    private static DadosDasVersoesPublicadas Publicadas(params DadoColetado[][] versoes) =>
        VersoesPublicadasDeTeste.SemEixosCongelados([.. versoes.Select(static itens => VersoesPublicadasDeTeste.Versao([], itens))]);

    private static DadosDasVersoesPublicadas PublicadasNoLugar(bool campo, DadoColetado publicado)
    {
        if (!campo)
        {
            return Publicadas([publicado]);
        }

        Result<GrupoColetado> grupo = GrupoColetadoDeTeste.Agrupando("GRUPO", 0)
            .ComRotulo("Grupo")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(publicado)
            .Criar();
        grupo.IsSuccess.Should().BeTrue(grupo.Error?.Message);
        return VersoesPublicadasDeTeste.SemEixosCongelados([VersoesPublicadasDeTeste.Versao([], [], [grupo.Value!])]);
    }

    private static DadoColetado Coletado(
        TipoDeCampo tipo = TipoDeCampo.SimOuNao, string classificacao = "PESSOAL", string rotulo = "Tem renda?", string? ajuda = null, string dado = Dado) =>
        DadoColetadoDeTeste.Coletando(dado, 0)
            .ComRotulo(rotulo)
            .DoTipo(tipo)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComClassificacao(classificacao)
            .ComAjuda(ajuda)
            .Construir();
}
