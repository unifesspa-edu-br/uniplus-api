namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// Os formulários, os cálculos dos dados e a referência temporal são copiados com a posição que cada parte tinha na lista enviada e
/// cada código como foi escrito; o que é só de leitura e o <c>ordem</c> de página, termo, opção e regra não entram, e o bloco ausente
/// ou malformado dá lista vazia ou nulo, sem exceção.
/// </summary>
public sealed class ColetaDoDocumentoLidaTests
{
    private const string Completo = """
        {
          "formularios": [
            { "codigo": "INSCRICAO", "obrigatorio": true, "faseChave": "inscricao", "titulo": "Formulário de inscrição",
              "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "2027-03-10T00:00:00Z",
              "consequenciaDaFaltaDeEnvio": "ELIMINA_DO_PROCESSO", "consequenciaDaFaltaDeEnvioRotulo": "só leitura",
              "modeloOrigemCodigo": "MODELO_A", "modeloOrigemNome": "Modelo A",
              "paginas": [
                { "codigo": "PAG_DOIS", "ordem": 9, "tipo": "SECAO", "tipoRotulo": "Seção", "titulo": "Segunda", "descricao": "Texto", "aviso": "Atenção",
                  "exibicao": [ [ { "codigoDoDado": "UF", "operador": "IGUAL", "valor": "PA" } ] ] },
                { "codigo": "PAG_UM", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "blocoRotulo": "só leitura" } ],
              "itens": [
                { "codigoDoDado": "UF", "paginaCodigo": "PAG_DOIS", "ordem": 3, "rotulo": "Estado", "ajuda": "Escolha", "pedirConfirmacao": true,
                  "obrigatoriedade": { "tipo": "QUANDO", "tipoRotulo": "só leitura", "quando": [ [ { "codigoDoDado": "SEXO", "operador": "IGUAL", "valor": "F" } ] ] },
                  "exibicao": null,
                  "restricoes": [
                    { "tipo": "FAIXA_NUMERICA", "tipoRotulo": "só leitura", "minimo": 0.5, "maximo": 10 },
                    { "tipo": "OPCOES_PERMITIDAS", "entradas": [ { "valores": [ "PA", "AP" ] }, { "quando": [ [ { "codigoDoDado": "SEXO", "operador": "IGUAL", "valor": "M" } ] ], "valores": [ "SP" ] } ] },
                    { "tipo": "OPCOES_DAS_RESPOSTAS", "codigosDosDados": [ "UF_A", "UF_B" ] },
                    { "tipo": "FAIXA_DE_DATA", "dataMinima": { "referenciaDaData": "DATA_FIXA", "data": "2000-01-31" }, "dataMaxima": { "referenciaDaData": "ENVIO", "anos": 10, "dias": -2 } } ],
                  "impedimento": { "quando": [ [ { "codigoDoDado": "UF", "operador": "IGUAL", "valor": "SP" } ] ], "mensagem": "Não pode" },
                  "opcoes": [ { "codigo": "PA", "rotulo": "Pará" }, { "codigo": "AP" } ] },
                { "codigoDoDado": "SEXO", "ordem": 0 } ],
              "grupos": [
                { "codigo": "FAMILIA", "paginaCodigo": "PAG_UM", "ordem": 1, "rotulo": "Composição", "minimo": 0, "maximo": null, "incluiCandidato": true,
                  "exibicao": [ [ { "codigoDoDado": "UF", "operador": "IGUAL", "valor": "PA" } ] ], "obrigatoriedade": { "tipo": "NUNCA" },
                  "subitens": [ { "codigoDoDado": "NOME_DO_MEMBRO", "ordem": 0 }, { "codigoDoDado": "RENDA_DO_MEMBRO", "ordem": 1, "opcoes": [ { "codigo": "X" } ] } ] } ],
              "termos": [
                { "codigo": "TERMO_B", "ordem": 5, "termoCodigo": "CONSENTIMENTO", "versaoNumero": 2, "obrigatoriedade": { "tipo": "SEMPRE" },
                  "exibicao": [ [ { "codigoDoDado": "UF", "operador": "IGUAL", "valor": "PA" } ] ] },
                { "codigo": "TERMO_A", "ordem": 0, "termoCodigo": "USO", "versaoNumero": 1 } ] },
            { "codigo": "COMPLEMENTAR" } ],
          "coleta": {
            "referenciaTemporalDosDados": { "tipo": "DATA_ESPECIFICA", "tipoRotulo": "só leitura", "data": "2027-03-15", "faseChave": "inscricao" },
            "calculosDosDados": [
              { "codigoDoDado": "FAIXA_DE_RENDA", "regras": [
                  { "ordem": 7, "contribui": "ATE_UM", "quando": [ [ { "codigoDoDado": "RENDA", "operador": "MENOR_IGUAL", "valor": 1518 } ] ] },
                  { "ordem": 2, "contribui": null, "quando": null } ] },
              { "codigoDoDado": "SEM_REGRAS" } ] }
        }
        """;

    private static DeclaracoesDoDocumento Lidas(string json) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(json)!.AsObject());

    private static string Escrita(CondicaoSobreDadoNoDocumento condicao) => $"{condicao.CodigoDoDado} {condicao.Operador} {condicao.Valor?.GetRawText()}";

    private static FormularioNoDocumento Inscricao() => Lidas(Completo).Formularios[0];

    [Fact(DisplayName = "O formulário guarda a posição, o código, a fase e a consequência, sem o que é só de leitura")]
    public void Formulario_TemAPosicaoEOsCodigosComoEscritos()
    {
        IReadOnlyList<FormularioNoDocumento> formularios = Lidas(Completo).Formularios;

        formularios.Select(static f => (f.PosicaoNoDocumento, f.Codigo)).Should().Equal((0, "INSCRICAO"), (1, "COMPLEMENTAR"));
        formularios[0].FaseChave.Should().Be("inscricao");
        formularios[0].Obrigatorio.Should().BeTrue();
        formularios[0].PrazoDeEnvio!.Inicio.Should().Be(new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero));
        formularios[0].PrazoDeEnvio!.Fim.Should().Be(new DateTimeOffset(2027, 3, 10, 0, 0, 0, TimeSpan.Zero));
        formularios[0].Titulo.Should().Be("Formulário de inscrição");
        formularios[0].ConsequenciaDaFaltaDeEnvio.Should().Be(ConsequenciaDoDescumprimento.EliminaDoProcesso);
        formularios[1].Should().BeEquivalentTo(new FormularioNoDocumento(1, "COMPLEMENTAR", null) { PrazoDeEnvio = new(null, null) });
    }

    [Fact(DisplayName = "A página segue a posição na lista, e a ordem escrita é ignorada")]
    public void Paginas_SeguemAPosicaoNaLista()
    {
        IReadOnlyList<PaginaNoDocumento> paginas = Inscricao().Paginas;

        paginas.Select(static p => (p.PosicaoNoDocumento, p.Codigo, p.Tipo)).Should().Equal((0, "PAG_DOIS", "SECAO"), (1, "PAG_UM", "BLOCO"));
        (paginas[0].Titulo, paginas[0].Descricao, paginas[0].Aviso).Should().Be(("Segunda", "Texto", "Atenção"));
        paginas[1].Bloco.Should().Be("REVISAO_E_ACEITE");
    }

    [Fact(DisplayName = "A exibição da página vem como alternativas de condições, e a ausente é nula")]
    public void Pagina_Exibicao_DistingueAusenteDeLista()
    {
        IReadOnlyList<PaginaNoDocumento> paginas = Inscricao().Paginas;

        paginas[0].Exibicao.Should().HaveCount(1);
        Escrita(paginas[0].Exibicao![0][0]).Should().Be("UF IGUAL \"PA\"");
        paginas[1].Exibicao.Should().BeNull();
    }

    [Fact(DisplayName = "O item guarda a posição, a ordem escrita e o texto")]
    public void Item_TemAPosicaoEAOrdemEscrita()
    {
        IReadOnlyList<ItemNoDocumento> itens = Inscricao().Itens;

        itens.Select(static i => (i.PosicaoNoDocumento, i.CodigoDoDado, i.Ordem)).Should().Equal((0, "UF", "3"), (1, "SEXO", "0"));
        itens[0].PaginaCodigo.Should().Be("PAG_DOIS");
        (itens[0].Rotulo, itens[0].Ajuda, itens[0].PedirConfirmacao).Should().Be(("Estado", "Escolha", true));
        itens[1].PedirConfirmacao.Should().BeNull();
    }

    [Fact(DisplayName = "A obrigatoriedade e o impedimento do item guardam o tipo, as condições e a mensagem")]
    public void Item_ObrigatoriedadeEImpedimento_SaoCopiados()
    {
        ItemNoDocumento item = Inscricao().Itens[0];

        item.Obrigatoriedade!.Tipo.Should().Be("QUANDO");
        item.Obrigatoriedade.Quando![0][0].CodigoDoDado.Should().Be("SEXO");
        item.Impedimento!.Mensagem.Should().Be("Não pode");
        item.Impedimento.Quando![0][0].CodigoDoDado.Should().Be("UF");
        Inscricao().Itens[1].Obrigatoriedade.Should().BeNull();
        Inscricao().Itens[1].Impedimento.Should().BeNull();
    }

    [Fact(DisplayName = "A exibição do item nula no documento fica nula")]
    public void Item_ExibicaoNula_FicaNula() => Inscricao().Itens[0].Exibicao.Should().BeNull();

    [Fact(DisplayName = "A opção segue a posição na lista, com o código e o rótulo como escritos")]
    public void Opcoes_SeguemAPosicaoNaLista()
    {
        Inscricao().Itens[0].Opcoes.Should().Equal(new OpcaoNoDocumento(0, "PA", "Pará"), new OpcaoNoDocumento(1, "AP", null));
        Inscricao().Itens[1].Opcoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "A restrição segue a posição na lista, com o tipo e a faixa numérica como escritos")]
    public void Restricoes_GuardamOTipoEAFaixa()
    {
        IReadOnlyList<RestricaoDeValorNoDocumento> restricoes = Inscricao().Itens[0].Restricoes;

        restricoes.Select(static r => (r.PosicaoNoDocumento, r.Tipo)).Should().Equal(
            (0, "FAIXA_NUMERICA"), (1, "OPCOES_PERMITIDAS"), (2, "OPCOES_DAS_RESPOSTAS"), (3, "FAIXA_DE_DATA"));
        (restricoes[0].Minimo, restricoes[0].Maximo).Should().Be(("0.5", "10"));
        restricoes[0].DataMinima.Should().BeNull();
    }

    [Fact(DisplayName = "As entradas de opções e os códigos dos dados da restrição são copiados, e a condição ausente é nula")]
    public void Restricoes_GuardamEntradasECodigos()
    {
        IReadOnlyList<RestricaoDeValorNoDocumento> restricoes = Inscricao().Itens[0].Restricoes;

        restricoes[1].Entradas.Select(static e => e.Valores).Should().SatisfyRespectively(
            primeira => primeira.Should().Equal("PA", "AP"), segunda => segunda.Should().Equal("SP"));
        restricoes[1].Entradas[0].Quando.Should().BeNull();
        restricoes[1].Entradas[1].Quando![0][0].Operador.Should().Be("IGUAL");
        restricoes[2].CodigosDosDados.Should().Equal("UF_A", "UF_B");
    }

    [Fact(DisplayName = "O mínimo e o máximo fora do alcance do decimal chegam como o texto escrito, e não somem")]
    public void Restricao_LimiteEnorme_ChegaComoTexto()
    {
        RestricaoDeValorNoDocumento restricao = Lidas("""
            { "formularios": [ { "itens": [ { "restricoes": [ { "tipo": "FAIXA_NUMERICA", "minimo": -1e100, "maximo": 12345678901234567890123456789.5 } ] } ] } ] }
            """).Formularios.Single().Itens.Single().Restricoes.Single();

        (restricao.Minimo, restricao.Maximo).Should().Be(("-1e100", "12345678901234567890123456789.5"));
    }

    [Fact(DisplayName = "Os inteiros do grupo, do item e do termo fora do alcance do inteiro chegam como o texto escrito, e não somem")]
    public void Inteiros_Enormes_ChegamComoTexto()
    {
        FormularioNoDocumento formulario = Lidas("""
            { "formularios": [ { "itens": [ { "ordem": 2147483648 } ], "termos": [ { "versaoNumero": 99999999999 } ],
                                 "grupos": [ { "ordem": 2147483649, "minimo": 3000000000, "maximo": 2147483648 } ] } ] }
            """).Formularios.Single();

        formulario.Itens.Single().Ordem.Should().Be("2147483648");
        formulario.Termos.Single().VersaoNumero.Should().Be("99999999999");
        (formulario.Grupos.Single().Ordem, formulario.Grupos.Single().Minimo, formulario.Grupos.Single().Maximo).Should().Be(("2147483649", "3000000000", "2147483648"));
    }

    [Fact(DisplayName = "O limite nulo ou ausente é nulo, e o escrito como texto segue como texto")]
    public void Restricao_LimiteNuloOuTexto_NaoViraNumero()
    {
        RestricaoDeValorNoDocumento restricao = Lidas("""{ "formularios": [ { "itens": [ { "restricoes": [ { "minimo": null, "maximo": "abc" } ] } ] } ] }""")
            .Formularios.Single().Itens.Single().Restricoes.Single();

        (restricao.Minimo, restricao.Maximo).Should().Be((null, "abc"));
    }

    [Fact(DisplayName = "A condição das entradas de opções ausente é nula, e a lista vazia enviada fica vazia")]
    public void Entrada_Quando_DistingueAusenteDeVazio()
    {
        IReadOnlyList<EntradaDeOpcoesNoDocumento> entradas = Lidas("""
            { "formularios": [ { "itens": [ { "restricoes": [ { "entradas": [ { "valores": [ "A" ] }, { "quando": null, "valores": [ "B" ] }, { "quando": [], "valores": [ "C" ] } ] } ] } ] } ] }
            """).Formularios.Single().Itens.Single().Restricoes.Single().Entradas;

        entradas.Select(static e => e.Quando is null).Should().Equal(true, true, false);
        entradas[2].Quando.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os limites da faixa de data guardam a data como texto e o deslocamento em anos e dias")]
    public void Restricoes_GuardamOsLimitesDeData()
    {
        RestricaoDeValorNoDocumento faixa = Inscricao().Itens[0].Restricoes[3];

        faixa.DataMinima.Should().Be(new LimiteDeDataNoDocumento("DATA_FIXA", "2000-01-31", null, null));
        faixa.DataMaxima.Should().Be(new LimiteDeDataNoDocumento("ENVIO", null, 10, -2));
    }

    [Fact(DisplayName = "O grupo guarda a posição e a ordem escrita, e os subitens a posição dentro do grupo")]
    public void Grupo_TemOsSubitensComAPosicaoNoGrupo()
    {
        GrupoNoDocumento grupo = Inscricao().Grupos.Single();

        (grupo.PosicaoNoDocumento, grupo.Codigo, grupo.PaginaCodigo, grupo.Ordem).Should().Be((0, "FAMILIA", "PAG_UM", "1"));
        (grupo.Rotulo, grupo.Minimo, grupo.Maximo, grupo.IncluiCandidato).Should().Be(("Composição", "0", null, true));
        grupo.Obrigatoriedade!.Tipo.Should().Be("NUNCA");
        grupo.Exibicao.Should().HaveCount(1);
        grupo.Subitens.Select(static s => (s.PosicaoNoDocumento, s.CodigoDoDado)).Should().Equal((0, "NOME_DO_MEMBRO"), (1, "RENDA_DO_MEMBRO"));
        grupo.Subitens[1].Opcoes.Should().Equal(new OpcaoNoDocumento(0, "X", null));
    }

    [Fact(DisplayName = "O termo segue a posição na lista, com o código do termo e o número da versão como escritos")]
    public void Termos_SeguemAPosicaoNaLista()
    {
        IReadOnlyList<TermoNoDocumento> termos = Inscricao().Termos;

        termos.Select(static t => (t.PosicaoNoDocumento, t.Codigo, t.TermoCodigo, t.VersaoNumero)).Should().Equal(
            (0, "TERMO_B", "CONSENTIMENTO", "2"), (1, "TERMO_A", "USO", "1"));
        termos[0].Obrigatoriedade!.Tipo.Should().Be("SEMPRE");
        termos[0].Exibicao.Should().HaveCount(1);
        termos[1].Obrigatoriedade.Should().BeNull();
        termos[1].Exibicao.Should().BeNull();
    }

    [Fact(DisplayName = "O cálculo e a regra seguem a posição na lista")]
    public void Calculos_SeguemAPosicaoNaLista()
    {
        IReadOnlyList<CalculoNoDocumento> calculos = Lidas(Completo).CalculosDosDados;

        calculos.Select(static c => (c.PosicaoNoDocumento, c.CodigoDoDado)).Should().Equal((0, "FAIXA_DE_RENDA"), (1, "SEM_REGRAS"));
        calculos[0].Regras.Select(static r => (r.PosicaoNoDocumento, r.Contribui)).Should().Equal((0, "ATE_UM"), (1, null));
        Escrita(calculos[0].Regras[0].Quando![0][0]).Should().Be("RENDA MENOR_IGUAL 1518");
        calculos[1].Regras.Should().BeEmpty();
    }

    [Fact(DisplayName = "A regra de cálculo com a condição nula no documento fica com a condição nula")]
    public void Regra_SemCondicao_FicaNula() => Lidas(Completo).CalculosDosDados[0].Regras[1].Quando.Should().BeNull();

    [Fact(DisplayName = "A referência temporal guarda o tipo, a data como texto e a chave da fase, sem o rótulo")]
    public void ReferenciaTemporal_GuardaADataComoTexto() =>
        Lidas(Completo).ReferenciaTemporal.Should().Be(new ReferenciaTemporalNoDocumento("DATA_ESPECIFICA", "2027-03-15", "inscricao"));

    [Fact(DisplayName = "A lista de condições vazia enviada na página, no termo e no item fica vazia, e não nula")]
    public void ListaVazia_FicaVazia()
    {
        FormularioNoDocumento formulario = Lidas("""
            { "formularios": [ { "paginas": [ { "exibicao": [] } ], "termos": [ { "exibicao": [] } ],
                                 "itens": [ { "exibicao": [], "obrigatoriedade": { "tipo": "QUANDO", "quando": [] }, "impedimento": { "quando": [] } } ] } ] }
            """).Formularios.Single();

        formulario.Paginas.Single().Exibicao.Should().NotBeNull().And.BeEmpty();
        formulario.Termos.Single().Exibicao.Should().NotBeNull().And.BeEmpty();
        formulario.Itens.Single().Exibicao.Should().NotBeNull().And.BeEmpty();
        formulario.Itens.Single().Obrigatoriedade!.Quando.Should().NotBeNull().And.BeEmpty();
        formulario.Itens.Single().Impedimento!.Quando.Should().NotBeNull().And.BeEmpty();
    }

    [Fact(DisplayName = "A lista de condições vazia enviada na regra de cálculo fica vazia, e não nula")]
    public void RegraDeCalculo_ListaVazia_FicaVazia() =>
        Lidas("""{ "coleta": { "calculosDosDados": [ { "regras": [ { "quando": [] } ] } ] } }""")
            .CalculosDosDados.Single().Regras.Single().Quando.Should().NotBeNull().And.BeEmpty();

    [Theory(DisplayName = "O documento sem esses blocos, ou com eles vazios ou malformados, dá listas vazias e nulos")]
    [InlineData("{}")]
    [InlineData("""{ "formularios": [], "coleta": {} }""")]
    [InlineData("""{ "formularios": null, "coleta": null }""")]
    [InlineData("""{ "formularios": "x", "coleta": [] }""")]
    [InlineData("""{ "coleta": { "referenciaTemporalDosDados": null, "calculosDosDados": 3 } }""")]
    public void BlocosAusentesOuMalformados_DaoListasVazias(string json)
    {
        DeclaracoesDoDocumento lidas = Lidas(json);

        lidas.Formularios.Should().BeEmpty();
        lidas.CalculosDosDados.Should().BeEmpty();
        lidas.ReferenciaTemporal.Should().BeNull();
    }

    [Fact(DisplayName = "O formulário só com listas vazias de partes leem sem exceção, com as partes sem os valores")]
    public void PartesSemOsValores_LeemSemExcecao()
    {
        FormularioNoDocumento formulario = Lidas("""
            { "formularios": [ { "itens": [ { "paginaCodigo": null, "impedimento": null, "restricoes": [ {} ], "obrigatoriedade": {} } ],
                                 "grupos": [ {} ], "termos": [ { "versaoNumero": "x" } ], "paginas": [ {} ] } ] }
            """).Formularios.Single();

        formulario.Codigo.Should().BeNull();
        formulario.Itens.Single().CodigoDoDado.Should().BeNull();
        formulario.Itens.Single().Restricoes.Single().Tipo.Should().BeNull();
        formulario.Grupos.Single().Subitens.Should().BeEmpty();
        formulario.Termos.Single().VersaoNumero.Should().Be("x");
        formulario.Paginas.Single().Codigo.Should().BeNull();
    }

    [Fact(DisplayName = "A obrigatoriedade sem tipo nem condição fica com o tipo e a condição nulos")]
    public void Obrigatoriedade_SemValores_FicaNula()
    {
        ObrigatoriedadeNoDocumento obrigatoriedade = Lidas("""{ "formularios": [ { "itens": [ { "obrigatoriedade": {} } ] } ] }""")
            .Formularios.Single().Itens.Single().Obrigatoriedade!;

        obrigatoriedade.Tipo.Should().BeNull();
        obrigatoriedade.Quando.Should().BeNull();
    }
}
