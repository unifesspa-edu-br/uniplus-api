namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

/// <summary>
/// As restrições de valor lidas do texto do documento (limites e condição das opções), a unicidade de código entre formulários só entre
/// os adotados e o código do que ficou de fora de um grupo recusado.
/// </summary>
public sealed class LeituraDaColetaComLimitesEUnicidadeTests
{
    private static string?[] Ponteiros(ColetaLida lida) => [.. Causas(lida).Select(static causa => causa.Ponteiro)];

    private static ColetaLida LerRestricao(RestricaoDeValorNoDocumento restricao) =>
        Ler(DoFormulario(0).ComItens(Item(0, Renda, 1) with { Restricoes = [restricao] }));

    [Fact(DisplayName = "A condição das opções com lista vazia é recusada no campo dela, e a ausente vale sempre")]
    public void EntradaDeOpcoes_ComListaVazia_ERecusada()
    {
        RestricaoDeValorNoDocumento vazia = new(0, "OPCOES_PERMITIDAS") { Entradas = [new(null, ["MEDIO"]), new([], ["SUPERIOR"])] };
        RestricaoDeValorNoDocumento ausente = new(0, "OPCOES_PERMITIDAS") { Entradas = [new(null, ["MEDIO"])] };

        ColetaLida recusada = Ler(DoFormulario(0).ComItens(Item(0, Escolaridade, 1) with { Restricoes = [vazia] }));
        ColetaLida valida = Ler(DoFormulario(0).ComItens(Item(0, Escolaridade, 1) with { Restricoes = [ausente] }));

        Causas(recusada).Should().Equal(("/formularios/0/itens/0/restricoes/0/entradas/1/quando", "ClausulaDnf.ClausulaVazia"));
        recusada.Coleta.Campos.Should().BeEmpty();
        Causas(valida).Should().BeEmpty();
    }

    [Theory(DisplayName = "O limite presente que não é número ou não cabe num decimal é recusado no campo dele, sem repetir o texto")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("1e40")]
    [InlineData("1.00000000000000000000000000001")]
    [InlineData("12345678901234567890.123456789012")]
    public void Limite_Ilegivel_ERecusadoNoCampo(string texto)
    {
        ColetaLida lida = LerRestricao(new(0, "FAIXA_NUMERICA") { Minimo = texto, Maximo = "10" });

        Causas(lida).Should().Equal(("/formularios/0/itens/0/restricoes/0/minimo", RestricaoValorErrorCodes.LimitesIncoerentes));
        lida.Coleta.Campos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O limite ilegível não esconde a recusa independente da fábrica, como as respostas sem dados citados")]
    public void LimiteIlegivel_SomaACausaIndependenteDaFabrica()
    {
        ColetaLida lida = LerRestricao(new(0, "OPCOES_DAS_RESPOSTAS") { Minimo = "1.00000000000000000000000000001" });

        Causas(lida).Should().Equal(
            ("/formularios/0/itens/0/restricoes/0/minimo", RestricaoValorErrorCodes.LimitesIncoerentes),
            ("/formularios/0/itens/0/restricoes/0", RestricaoValorErrorCodes.DadosVazios));
        lida.Coleta.Campos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A faixa com limite ilegível não ganha causa de limites incoerentes por causa do limite tratado como ausente")]
    public void LimiteIlegivel_NaFaixa_NaoCriaCausaDerivada()
    {
        ColetaLida lida = LerRestricao(new(0, "FAIXA_NUMERICA") { Minimo = "x", Maximo = "-5" });

        Causas(lida).Should().Equal(("/formularios/0/itens/0/restricoes/0/minimo", RestricaoValorErrorCodes.LimitesIncoerentes));
    }

    [Fact(DisplayName = "Os dois limites ilegíveis voltam juntos, e o ausente e o decimal com ponto valem")]
    public void Limites_AcumulamEAusenteVale()
    {
        ColetaLida recusada = LerRestricao(new(0, "FAIXA_NUMERICA") { Minimo = "x", Maximo = "y" });
        ColetaLida valida = LerRestricao(new(0, "FAIXA_NUMERICA") { Minimo = "0.5", Maximo = null });

        Ponteiros(recusada).Should().Equal("/formularios/0/itens/0/restricoes/0/minimo", "/formularios/0/itens/0/restricoes/0/maximo");
        Causas(valida).Should().BeEmpty();
        valida.Coleta.Campos.Should().ContainSingle();
    }

    [Theory(DisplayName = "O decimal que cabe sem perder dígito é lido, inclusive com zeros à direita, expoente e sinal")]
    [InlineData("1.50")]
    [InlineData("-0.5")]
    [InlineData("1E2")]
    [InlineData("12345678901234567890.12")]
    [InlineData("79228162514264337593543950335")]
    public void Decimal_SemPerda_ELido(string texto)
    {
        ColetaLida lida = LerRestricao(new(0, "FAIXA_NUMERICA") { Minimo = texto });

        Causas(lida).Should().BeEmpty();
    }

    [Theory(DisplayName = "O inteiro que estoura 32 bits no grupo é recusado no campo dele, e a ordem do item e a versão do termo também")]
    [InlineData("2147483648")]
    [InlineData("abc")]
    [InlineData("1.5")]
    public void Inteiro_Ilegivel_ERecusadoNoCampo(string texto)
    {
        FormularioNoDocumento formulario = FormularioComInteirosIlegiveis(texto);

        ColetaLida lida = Ler(formulario);

        Ponteiros(lida).Should().Equal(
            "/formularios/0/itens/0/ordem",
            "/formularios/0/grupos/0/ordem",
            "/formularios/0/grupos/0/minimo",
            "/formularios/0/grupos/0/maximo",
            "/formularios/0/termos/0/versaoNumero");
        Causas(lida).Select(static causa => causa.Codigo).Should().Equal(
            "ItemFormulario.OrdemInvalida", "GrupoFormulario.OrdemInvalida", "GrupoFormulario.ContagemIncoerente", "GrupoFormulario.ContagemIncoerente", "TermoExigidoFormulario.VersaoNaoEncontrada");
    }

    private static FormularioNoDocumento FormularioComInteirosIlegiveis(string texto) =>
        DoFormulario(0)
            .ComItens(Item(0, Renda, 1) with { Ordem = texto })
            .ComGrupos(Grupo(0, "FAMILIARES", 1, Item(0, RendaDoMembro, 1)) with { Minimo = texto, Maximo = texto, Ordem = texto })
            .ComTermos(TermoExigido(0, "VERACIDADE", "TERMO_VERACIDADE", 1) with { VersaoNumero = texto });

    [Fact(DisplayName = "O inteiro ausente segue como antes: o mínimo do grupo que falta é obrigatório e o máximo ausente é sem limite")]
    public void Inteiro_Ausente_SegueComoAntes()
    {
        GrupoNoDocumento grupo = Grupo(0, "FAMILIARES", 1, Item(0, RendaDoMembro, 1)) with { Minimo = null, Maximo = null };

        ColetaLida lida = Ler(DoFormulario(0).ComGrupos(grupo));

        Ponteiros(lida).Should().Equal("/formularios/0/grupos/0/minimo");
    }

    [Fact(DisplayName = "O formulário recusado não faz o item do outro formulário ser repetido")]
    public void FormularioRecusado_NaoGeraRepeticaoNoOutro()
    {
        FormularioNoDocumento recusado = DoFormulario(0, "com defeito").ComItens(Item(0, Renda, 1));
        FormularioNoDocumento adotado = DoFormulario(1, "OUTRO").ComItens(Item(0, Renda, 1));

        ColetaLida lida = Ler(recusado, adotado);

        lida.Coleta.Campos.Select(static campo => campo.DadoCodigo).Should().Equal(Renda);
        Ponteiros(lida).Should().OnlyContain(ponteiro => ponteiro!.StartsWith("/formularios/0", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O dado repetido entre dois formulários adotados continua recusado no segundo")]
    public void DadoRepetidoEntreFormulariosAdotados_ERecusadoNoSegundo()
    {
        ColetaLida lida = Ler(DoFormulario(0).ComItens(Item(0, Renda, 1)), DoFormulario(1, "OUTRO").ComItens(Item(0, Renda, 1)));

        Ponteiros(lida).Should().Equal("/formularios/1/itens/0/codigoDoDado");
    }

    [Fact(DisplayName = "O campo válido de um grupo recusado é registrado como não adotado, junto com o campo recusado e o grupo")]
    public void CampoValidoDeGrupoRecusado_ERegistradoComoNaoAdotado()
    {
        FormularioNoDocumento formulario = DoFormulario(0).ComGrupos(Grupo(0, "FAMILIARES", 1, Item(0, "DADO_QUE_NAO_EXISTE", 1), Item(1, RendaDoMembro, 2)));

        ColetaLida lida = Ler(formulario);

        lida.Coleta.GruposColetados.Should().BeEmpty();
        lida.Origem.GrupoEnviadoSemAdocao("FAMILIARES").Should().BeTrue();
        new[] { "DADO_QUE_NAO_EXISTE", RendaDoMembro }.Should().OnlyContain(dado => lida.Origem.GrupoDoDadoEnviadoSemAdocao(dado) == "FAMILIARES");
    }

    [Fact(DisplayName = "O valor da taxa que não é número é recusado no campo do valor, sem esconder as outras causas")]
    public void ValorDaTaxa_Ilegivel_ERecusadoNoCampo()
    {
        DivulgacaoETaxaLidas lidas = DivulgacaoETaxaLidas.Ler(new(DocumentoLidoDeTeste.Identificacao(), []) { Taxa = new(true, "doze", []) });

        lidas.DivulgacaoETaxa.ConfiguracaoTaxaInscricao.Should().BeNull();
        lidas.Origem.PartesRecusadas.Select(static parte => parte.Causa.Field).Should().Equal("/taxaDeInscricao/valor", "/taxaDeInscricao/fundamentos");
    }
}
