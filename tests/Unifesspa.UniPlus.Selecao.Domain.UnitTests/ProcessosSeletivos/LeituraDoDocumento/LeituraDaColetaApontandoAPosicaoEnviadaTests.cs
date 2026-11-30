namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>
/// A origem registra, para cada formulário adotado, as listas dele (itens, grupos, subitens, páginas e termos) com a posição em que cada
/// parte veio no documento, para a causa apontar a posição enviada mesmo quando o formulário não é o primeiro e quando há parte
/// recusada antes dela.
/// </summary>
public sealed class LeituraDaColetaApontandoAPosicaoEnviadaTests
{
    private const string Outro = "OUTRO_FORMULARIO";

    private static FormularioNoDocumento Primeiro() => DoFormulario(0).ComItens(Item(0, Escolaridade, 1));

    private static FormularioNoDocumento Segundo() => DoFormulario(1, Outro);

    [Fact(DisplayName = "O item adotado depois de um recusado, no segundo formulário, aponta a posição enviada")]
    public void Item_NoSegundoFormulario_ApontaAPosicaoEnviada()
    {
        ColetaLida lida = Ler(Primeiro(), Segundo().ComItens(Item(0, "DADO_QUE_NAO_EXISTE", 1), Item(1, Renda, 2), Item(2, BaixaRenda, 3)));

        lida.Origem.PosicaoDeOrigem("formularios[0].itens", 0).Should().Be(0);
        lida.Origem.PosicaoDeOrigem("formularios[1].itens", 0).Should().Be(1);
        lida.Origem.PosicaoDeOrigem("formularios[1].itens", 1).Should().Be(2);
        Causas(lida).Should().Equal(("/formularios/1/itens/0/codigoDoDado", "ItemFormulario.DadoDesconhecido"));
    }

    [Fact(DisplayName = "A recusa do item aponta a posição enviada dele, e o formulário recusado antes desloca o formulário")]
    public void Item_ComFormularioRecusadoAntes_ApontaAsPosicoesEnviadas()
    {
        FormularioNoDocumento recusado = DoFormulario(0, fase: "fase-digitada");

        ColetaLida lida = Ler(recusado, Segundo().ComItens(Item(0, Escolaridade, 1), Item(1, "DADO_QUE_NAO_EXISTE", 2)));

        lida.Origem.PosicaoDeOrigem("formularios", 0).Should().Be(1);
        lida.Origem.PosicaoDeOrigem("formularios[0].itens", 0).Should().Be(0);
        Ponteiros(lida).Should().Contain("/formularios/1/itens/1/codigoDoDado");
    }

    [Fact(DisplayName = "O grupo adotado depois de um recusado e os subitens dele, na ordem declarada e não na sequência enviada, apontam a posição enviada")]
    public void Grupo_ESubitem_ApontamAPosicaoEnviada()
    {
        GrupoNoDocumento recusado = Grupo(0, "RECUSADO", 1, Item(0, "DADO_QUE_NAO_EXISTE", 1));
        ItemNoDocumento comOpcaoRepetida = Item(4, BaixaRenda, 1).ComOpcoes(new(0, "A", "Primeira"), new(1, "A", "Repetida"));
        GrupoNoDocumento adotado = Grupo(1, "FAMILIARES", 2, Item(2, RendaDoMembro, 2), comOpcaoRepetida);

        ColetaLida lida = Ler(Primeiro(), Segundo().ComGrupos(recusado, adotado));

        lida.Origem.PosicaoDeOrigem("formularios[1].grupos", 0).Should().Be(1);
        lida.Origem.PosicaoDeOrigem("formularios[1].grupos[0].subitens", 0).Should().Be(4);
        lida.Origem.PosicaoDeOrigem("formularios[1].grupos[0].subitens", 1).Should().Be(2);
        Ponteiros(lida).Should().Contain("/formularios/1/grupos/0/subitens/0/codigoDoDado")
            .And.Contain("/formularios/1/grupos/1/subitens/4/opcoes/1/codigo");
    }

    [Fact(DisplayName = "O item recusado no formulário enviado antes de outro de código menor fica na lista do formulário dele, pela ordem do código")]
    public void ItemRecusado_NoFormularioForaDaOrdem_FicaNaListaDoFormularioDele()
    {
        FormularioNoDocumento zeta = DoFormulario(0, "ZETA").ComItens(Item(0, "DADO_QUE_NAO_EXISTE", 1), Item(1, Renda, 2));
        FormularioNoDocumento alfa = DoFormulario(1, "ALFA").ComItens(Item(0, Escolaridade, 1));

        ColetaLida lida = Ler(zeta, alfa);

        lida.Origem.PosicaoDeOrigem("formularios", 1).Should().Be(0);
        lida.Origem.PartesRecusadas.Should().ContainSingle().Which.Caminho.Should().Be("formularios[1].itens");
        lida.Origem.PartesRecusadasDe("formularios[0]").Should().BeEmpty();
        Ponteiros(lida).Should().Equal("/formularios/0/itens/0/codigoDoDado");
    }

    [Fact(DisplayName = "Os grupos enviados fora da ordem deles entram na origem pela ordem, e os subitens se nomeiam pela posição do grupo nela")]
    public void Grupos_ForaDaOrdem_EntramPelaOrdem()
    {
        GrupoNoDocumento depois = Grupo(0, "MORADORES", 2, Item(0, RendaDoMembro, 1));
        GrupoNoDocumento antes = Grupo(1, "FAMILIARES", 1, Item(3, BaixaRenda, 1));

        ColetaLida lida = Ler(Primeiro(), Segundo().ComGrupos(depois, antes));

        lida.Origem.PosicaoDeOrigem("formularios[1].grupos", 0).Should().Be(1);
        lida.Origem.PosicaoDeOrigem("formularios[1].grupos", 1).Should().Be(0);
        lida.Origem.PosicaoDeOrigem("formularios[1].grupos[0].subitens", 0).Should().Be(3);
    }

    [Fact(DisplayName = "As páginas do segundo formulário adotado entram na origem com a posição enviada de cada uma")]
    public void Pagina_NoSegundoFormulario_ApontaAPosicaoEnviada()
    {
        FormularioNoDocumento segundo = Segundo();

        ColetaLida lida = Ler(Primeiro(), segundo with { Paginas = [segundo.Paginas[0] with { PosicaoNoDocumento = 3 }, segundo.Paginas[1] with { PosicaoNoDocumento = 5 }] });

        lida.Origem.PosicaoDeOrigem("formularios[1].paginas", 0).Should().Be(3);
        lida.Origem.PosicaoDeOrigem("formularios[1].paginas", 1).Should().Be(5);
    }

    [Fact(DisplayName = "A página recusada aponta a posição enviada dela e recusa o formulário inteiro, sem listas na origem")]
    public void PaginaRecusada_ApontaAPosicaoEnviada()
    {
        FormularioNoDocumento segundo = Segundo();
        PaginaNoDocumento recusada = segundo.Paginas[0] with { Tipo = "TIPO_QUE_NAO_EXISTE" };

        ColetaLida lida = Ler(Primeiro(), segundo with { Paginas = [recusada, segundo.Paginas[1]] });

        Ponteiros(lida).Should().ContainSingle().Which.Should().Be("/formularios/1/paginas/0/tipo");
        lida.Coleta.Formularios.Should().ContainSingle();
    }

    [Fact(DisplayName = "O termo adotado depois de um recusado aponta a posição enviada, e a recusa dele também")]
    public void Termo_DepoisDeUmRecusado_ApontaAPosicaoEnviada()
    {
        CadastrosCitadosNoDocumento cadastros = new(LidoEm)
        {
            Catalogo = new()
            {
                DadosDoCandidato = CadastrosDaColeta().Catalogo.DadosDoCandidato,
                VersoesDeTermo = new Dictionary<(string, int), VersaoTermoEscolhida> { [("TERMO_VERACIDADE", 1)] = Termo("TERMO_VERACIDADE", 1) },
            },
        };
        FormularioNoDocumento segundo = Segundo().ComTermos(TermoExigido(0, "AUSENTE", "TERMO_QUE_NAO_EXISTE", 1), TermoExigido(1, "VERACIDADE", "TERMO_VERACIDADE", 1));

        ColetaLida lida = Ler(cadastros, Primeiro(), segundo);

        lida.Origem.PosicaoDeOrigem("formularios[1].termos", 0).Should().Be(1);
        Ponteiros(lida).Should().Equal("/formularios/1/termos/0/termoCodigo");
    }

    [Theory(DisplayName = "A posição que a lista registrada não tem é recusada, em cada lista de dentro do formulário adotado")]
    [InlineData("formularios[1].itens")]
    [InlineData("formularios[1].grupos")]
    [InlineData("formularios[1].grupos[0].subitens")]
    [InlineData("formularios[1].paginas")]
    [InlineData("formularios[1].termos")]
    public void PosicaoQueAListaNaoTem_ELancada(string lista)
    {
        ColetaLida lida = LerFormularioCompleto();

        Action consulta = () => lida.Origem.PosicaoDeOrigem(lista, 2);

        consulta.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static ColetaLida LerFormularioCompleto()
    {
        CadastrosCitadosNoDocumento cadastros = new(LidoEm)
        {
            Catalogo = new()
            {
                DadosDoCandidato = CadastrosDaColeta().Catalogo.DadosDoCandidato,
                VersoesDeTermo = new Dictionary<(string, int), VersaoTermoEscolhida> { [("TERMO_VERACIDADE", 1)] = Termo("TERMO_VERACIDADE", 1) },
            },
        };
        FormularioNoDocumento completo = Segundo()
            .ComItens(Item(0, "DADO_QUE_NAO_EXISTE", 1), Item(1, Renda, 2), Item(2, Escolaridade, 3))
            .ComGrupos(Grupo(0, "RECUSADO", 1, Item(0, "DADO_QUE_NAO_EXISTE", 1)), Grupo(1, "FAMILIARES", 2, Item(0, RendaDoMembro, 2), Item(1, BaixaRenda, 1)))
            .ComTermos(TermoExigido(0, "AUSENTE", "TERMO_QUE_NAO_EXISTE", 1), TermoExigido(1, "VERACIDADE", "TERMO_VERACIDADE", 1));

        return Ler(cadastros, DoFormulario(0).ComItens(), completo);
    }

    private static string?[] Ponteiros(ColetaLida lida) => [.. Causas(lida).Select(static causa => causa.Ponteiro)];
}
