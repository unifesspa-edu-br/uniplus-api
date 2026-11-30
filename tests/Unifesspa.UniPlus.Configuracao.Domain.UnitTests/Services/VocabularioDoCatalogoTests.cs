namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O catálogo como as regras o conferem: o descritor de cada dado citável, o domínio dos categóricos
/// que o catálogo não enumera, os dados do catálogo e as opções que cada campo do modelo oferece.
/// </summary>
public sealed class VocabularioDoCatalogoTests
{
    private const string Finalidade = "Comprovação da renda familiar.";

    [Fact(DisplayName = "O vocabulário do predicado traz os dados de sim ou não, numérico e de opção do candidato, na ordem do catálogo")]
    public void Descritores_SoOsDadosDoCandidatoQueOPredicadoSabeAvaliar()
    {
        DadoCandidato[] catalogo = CatalogoVariado();

        Dictionary<string, DescritorDadoCandidato> vocabulario = VocabularioDoCatalogo.Descritores(catalogo);

        vocabulario.Keys.Should().Equal("SIM_OU_NAO", "NUMERICO", "CATALOGO", "OPCOES_DO_PROCESSO", "UNIDADES_FEDERATIVAS");
        vocabulario.Values.Select(static descritor => descritor.TipoDominio).Should().Equal(
            TipoDominioDado.Booleano,
            TipoDominioDado.Numerico,
            TipoDominioDado.CategoricoEstatico,
            TipoDominioDado.CategoricoDinamico,
            TipoDominioDado.CategoricoDinamico);
    }

    [Fact(DisplayName = "O descritor do categórico global leva os códigos dos valores e os demais não levam domínio")]
    public void Descritores_CategoricoGlobal_LevaOsCodigosDosValores()
    {
        Dictionary<string, DescritorDadoCandidato> vocabulario = VocabularioDoCatalogo.Descritores(CatalogoVariado());

        vocabulario["CATALOGO"].ValoresDominio.Should().Equal("RURAL", "URBANA");
        vocabulario["OPCOES_DO_PROCESSO"].ValoresDominio.Should().BeNull();
        vocabulario["SIM_OU_NAO"].ValoresDominio.Should().BeNull();
    }

    [Fact(DisplayName = "O categórico global sem valores ainda não é citável")]
    public void Descritores_CategoricoGlobalSemValores_FicaDeFora()
    {
        DadoCandidato semValores = Dado("SEM_VALORES", TipoDoDado.Opcao, FonteValoresDado.Catalogo);

        VocabularioDoCatalogo.Descritores([semValores, Dado("SIM_OU_NAO")]).Keys.Should().Equal("SIM_OU_NAO");
    }

    [Fact(DisplayName = "O vocabulário do formulário traz também os dados de membro de grupo")]
    public void DescritoresDoFormulario_TrazOsDadosDeMembroDeGrupo()
    {
        DadoCandidato[] catalogo = CatalogoVariado();

        VocabularioDoCatalogo.DescritoresDoFormulario(catalogo).Keys.Should().Equal("SIM_OU_NAO", "NUMERICO", "CATALOGO", "OPCOES_DO_PROCESSO", "UNIDADES_FEDERATIVAS", "DO_MEMBRO");
    }

    [Fact(DisplayName = "O domínio dos categóricos: UF enumerada, município por formato, o que só o processo oferece sem restrição")]
    public void DominiosDinamicos_UmDominioPorFontePropriaDoCategorico()
    {
        Dictionary<string, DominioDeValores> dominios = VocabularioDoCatalogo.DominiosDinamicos(CatalogoDeFontes());

        dominios.Keys.Should().Equal("UNIDADES_FEDERATIVAS", "MUNICIPIOS", "OPCOES_DO_PROCESSO", "MODALIDADE", "MUNICIPIOS_DO_FADA", "TIPOS_DE_DEFICIENCIA", "MUNICIPIOS_PROVA_PRESENCIAL");
        dominios["UNIDADES_FEDERATIVAS"].Valores.Should().BeEquivalentTo(ReferenciaCidadeGeo.Ufs);
        dominios["UNIDADES_FEDERATIVAS"].Contem("XX").Should().BeFalse();
        dominios["MUNICIPIOS"].Valores.Should().BeNull();
        dominios["MUNICIPIOS"].Contem("não é município").Should().BeFalse();
    }

    [Theory(DisplayName = "O que só existe no processo ou em outro cadastro admite qualquer código")]
    [InlineData("OPCOES_DO_PROCESSO")]
    [InlineData("MODALIDADE")]
    [InlineData("MUNICIPIOS_DO_FADA")]
    [InlineData("TIPOS_DE_DEFICIENCIA")]
    [InlineData("MUNICIPIOS_PROVA_PRESENCIAL")]
    public void DominiosDinamicos_FonteForaDoCatalogo_AdmiteQualquerCodigo(string dado)
    {
        DominioDeValores dominio = VocabularioDoCatalogo.DominiosDinamicos(CatalogoDeFontes())[dado];

        dominio.Valores.Should().BeNull();
        dominio.Contem("QUALQUER_CODIGO").Should().BeTrue();
    }

    [Fact(DisplayName = "O dado do catálogo para as regras traz os tokens canônicos e os valores com a situação de cada um")]
    public void ParaRegras_TraduzODadoParaOsTokensDoCatalogo()
    {
        DadoCandidato global = Dado("CATALOGO", TipoDoDado.Opcao, FonteValoresDado.Catalogo, nome: "Zona de residência");
        global.AdicionarValorDominio("URBANA", "Zona urbana", 1, ativo: true).IsSuccess.Should().BeTrue();
        global.AdicionarValorDominio("RURAL", "Zona rural", 2, ativo: false).IsSuccess.Should().BeTrue();

        DadoDoCatalogo dado = VocabularioDoCatalogo.ParaRegras([global, Dado("SIM_OU_NAO")])["CATALOGO"];

        dado.Should().BeEquivalentTo(new DadoDoCatalogo(
            "CATALOGO", "Zona de residência", TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, OrigemDado.Declarado, "CAMPO_FORMULARIO:CATALOGO", FonteValoresDado.Catalogo, EscopoDado.Candidato, true,
            [new ValorDoCatalogo("URBANA", "Zona urbana", true), new ValorDoCatalogo("RURAL", "Zona rural", false)], false));
    }

    [Fact(DisplayName = "O dado sem fonte de valores nem valores vai ao catálogo das regras sem fonte e sem valores")]
    public void ParaRegras_DadoBooleano_SemFonteNemValores()
    {
        Dictionary<string, DadoDoCatalogo> dados = VocabularioDoCatalogo.ParaRegras([Dado("SIM_OU_NAO"), Dado("DO_MEMBRO", escopo: EscopoDado.MembroGrupo)]);

        dados.Keys.Should().Equal("SIM_OU_NAO", "DO_MEMBRO");
        dados["SIM_OU_NAO"].FonteValores.Should().BeNull();
        dados["SIM_OU_NAO"].Valores.Should().BeEmpty();
        dados["DO_MEMBRO"].Escopo.Should().Be(EscopoDado.MembroGrupo);
    }

    [Fact(DisplayName = "As opções do campo de categórico global são os valores ativos, por ordem e depois por código")]
    public void OpcoesDoModelo_CategoricoGlobal_ValoresAtivosEmOrdemDeApresentacao()
    {
        DadoCandidato global = Dado("CATALOGO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        global.AdicionarValorDominio("B", "Bê", 1, ativo: true).IsSuccess.Should().BeTrue();
        global.AdicionarValorDominio("A", "Á", 1, ativo: true).IsSuccess.Should().BeTrue();
        global.AdicionarValorDominio("C", "Cê", 2, ativo: true).IsSuccess.Should().BeTrue();
        global.AdicionarValorDominio("INATIVO", "Inativo", 0, ativo: false).IsSuccess.Should().BeTrue();
        global.AdicionarValorDominio("Z", "Zê", 0, ativo: true, "Orientação do Z").IsSuccess.Should().BeTrue();

        IReadOnlyList<ValorSelecionavel> opcoes = VocabularioDoCatalogo.OpcoesDoModelo([global], ConteudoCom("CATALOGO"))["CATALOGO"]!;

        opcoes.Select(static opcao => opcao.Codigo).Should().Equal("Z", "A", "B", "C");
        opcoes.Single(static opcao => opcao.Codigo == "Z").Should().Be(new ValorSelecionavel("Z", "Zê", 0, "Orientação do Z"));
    }

    [Fact(DisplayName = "As opções do campo de UF são as unidades federativas do Geo, com a posição de cada uma")]
    public void OpcoesDoModelo_FonteGeoUf_AsUnidadesFederativas()
    {
        DadoCandidato uf = Dado("UF", TipoDoDado.Opcao, FonteValoresDado.UnidadesFederativas);

        IReadOnlyList<ValorSelecionavel> opcoes = VocabularioDoCatalogo.OpcoesDoModelo([uf], ConteudoCom("UF"))["UF"]!;

        opcoes.Should().Equal(ReferenciaCidadeGeo.UnidadesFederativas.Select(static (uf, posicao) => new ValorSelecionavel(uf.Sigla, uf.Nome, posicao)));
    }

    [Fact(DisplayName = "Não há opções do catálogo para o categórico que o processo oferece, para o que não é categórico nem para o código que o catálogo não tem")]
    public void OpcoesDoModelo_SemOpcoesNoCatalogo_Nulas()
    {
        DadoCandidato[] catalogo = [Dado("OPCOES_DO_PROCESSO", TipoDoDado.Opcao, FonteValoresDado.OpcoesDoProcesso), Dado("MUNICIPIO", TipoDoDado.Opcao, FonteValoresDado.Municipios), Dado("SIM_OU_NAO")];

        Dictionary<string, IReadOnlyList<ValorSelecionavel>?> opcoes = VocabularioDoCatalogo.OpcoesDoModelo(catalogo, ConteudoCom("OPCOES_DO_PROCESSO", "MUNICIPIO", "SIM_OU_NAO", "AUSENTE"));

        opcoes.Keys.Should().Equal("OPCOES_DO_PROCESSO", "MUNICIPIO", "SIM_OU_NAO", "AUSENTE");
        opcoes.Values.Should().AllSatisfy(static opcoesDoCampo => opcoesDoCampo.Should().BeNull());
    }

    [Fact(DisplayName = "As opções do campo de grupo vêm do catálogo como as dos itens, e o agregado oferece as opções do dado de membro")]
    public void OpcoesDoModelo_CampoDeGrupoEAgregado_OpcoesDoDadoDeMembro()
    {
        DadoCandidato membro = DadoGlobalComValores("CATEGORIA_RENDA_MEMBRO_FAMILIA", EscopoDado.MembroGrupo, ("RURAL", true), ("URBANA", true));
        DadoCandidato agregado = CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("CATEGORIAS_RENDA_FAMILIA", "Categorias de renda", "Descrição do dado."),
            "CATEGORIA_RENDA_MEMBRO_FAMILIA",
            new CatalogoDeDados([membro], []),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        ConteudoDoModelo conteudo = ConteudoCom(
            [ConteudosDoModeloDeTeste.Grupo("FAMILIA", 0, null, ConteudosDoModeloDeTeste.Item("CATEGORIA_RENDA_MEMBRO_FAMILIA"))], "CATEGORIAS_RENDA_FAMILIA");

        Dictionary<string, IReadOnlyList<ValorSelecionavel>?> opcoes = VocabularioDoCatalogo.OpcoesDoModelo([membro, agregado], conteudo);

        opcoes.Keys.Should().Equal("CATEGORIAS_RENDA_FAMILIA", "CATEGORIA_RENDA_MEMBRO_FAMILIA");
        opcoes["CATEGORIAS_RENDA_FAMILIA"]!.Select(static opcao => opcao.Codigo).Should().Equal("RURAL", "URBANA");
        opcoes["CATEGORIA_RENDA_MEMBRO_FAMILIA"]!.Select(static opcao => opcao.Codigo).Should().Equal("RURAL", "URBANA");
    }

    [Fact(DisplayName = "O descritor do agregado categórico leva os códigos dos valores do dado de membro, na ordem em que o membro os declara, ativos ou não")]
    public void Descritores_AgregadoCategorico_ValoresDoDadoDeMembro()
    {
        (DadoCandidato membro, DadoCandidato agregado) = MembroEAgregadoDeRenda();

        Dictionary<string, DescritorDadoCandidato> doPredicado = VocabularioDoCatalogo.Descritores([membro, agregado]);
        Dictionary<string, DescritorDadoCandidato> doFormulario = VocabularioDoCatalogo.DescritoresDoFormulario([membro, agregado]);

        doPredicado.Keys.Should().Equal("CATEGORIAS_RENDA_FAMILIA");
        doPredicado["CATEGORIAS_RENDA_FAMILIA"].ValoresDominio.Should().Equal("RURAL", "URBANA");
        doFormulario.Keys.Should().Equal("CATEGORIA_RENDA_MEMBRO_FAMILIA", "CATEGORIAS_RENDA_FAMILIA");
        doFormulario["CATEGORIA_RENDA_MEMBRO_FAMILIA"].ValoresDominio.Should().Equal("RURAL", "URBANA");
        doFormulario["CATEGORIAS_RENDA_FAMILIA"].ValoresDominio.Should().Equal("RURAL", "URBANA");
    }

    [Fact(DisplayName = "O dado do agregado para as regras leva os valores do dado de membro, com a situação de cada um")]
    public void ParaRegras_AgregadoCategorico_ValoresDoDadoDeMembroComASituacao()
    {
        (DadoCandidato membro, DadoCandidato agregado) = MembroEAgregadoDeRenda();

        Dictionary<string, DadoDoCatalogo> dados = VocabularioDoCatalogo.ParaRegras([membro, agregado]);

        dados["CATEGORIAS_RENDA_FAMILIA"].Valores.Should().Equal(new ValorDoCatalogo("RURAL", "Rural", true), new ValorDoCatalogo("URBANA", "Urbana", false));
        dados["CATEGORIA_RENDA_MEMBRO_FAMILIA"].Valores.Should().Equal(new ValorDoCatalogo("RURAL", "Rural", true), new ValorDoCatalogo("URBANA", "Urbana", false));
    }

    [Fact(DisplayName = "A apresentação do dado traz o nome do catálogo e o tipo de campo que o domínio e a fonte dos valores admitem")]
    public void ApresentacaoDos_DadosDoCatalogo_NomeETipoDeCampo()
    {
        DadoCandidato renda = Dado("RENDA_DECLARADA", nome: "Renda declarada");
        DadoCandidato categoria = DadoGlobalComValores("CATEGORIA", EscopoDado.Candidato, ("RURAL", true));
        DadoCandidato idade = Dado("IDADE", TipoDoDado.Numerico);

        Dictionary<string, ApresentacaoDoDado> apresentacoes = VocabularioDoCatalogo.ApresentacaoDos([renda, categoria, idade], ["IDADE", "CATEGORIA", "RENDA_DECLARADA"]);

        apresentacoes.Keys.Should().Equal("IDADE", "CATEGORIA", "RENDA_DECLARADA");
        apresentacoes["RENDA_DECLARADA"].Should().Be(new ApresentacaoDoDado("RENDA_DECLARADA", "Renda declarada", TipoDeCampo.SimOuNao));
        apresentacoes["CATEGORIA"].Should().Be(new ApresentacaoDoDado("CATEGORIA", "CATEGORIA", TipoDeCampo.EscolhaUnica));
        apresentacoes["IDADE"].Should().Be(new ApresentacaoDoDado("IDADE", "IDADE", TipoDeCampo.Numero));
    }

    [Fact(DisplayName = "A apresentação do município do Geo é campo de município, e a das demais fontes de categórico, seleção única")]
    public void ApresentacaoDos_FonteDeValoresDoGeo_TipoDeCampoQueSoOTokenDaFonteProduz()
    {
        DadoCandidato municipio = Dado("MUNICIPIO_RESIDENCIA", TipoDoDado.Opcao, FonteValoresDado.Municipios);
        DadoCandidato uf = Dado("UF_RESIDENCIA", TipoDoDado.Opcao, FonteValoresDado.UnidadesFederativas);
        DadoCandidato opcoesDoProcesso = Dado("OPCAO_DO_PROCESSO", TipoDoDado.Opcao, FonteValoresDado.OpcoesDoProcesso);

        Dictionary<string, ApresentacaoDoDado> apresentacoes = VocabularioDoCatalogo.ApresentacaoDos(
            [municipio, uf, opcoesDoProcesso], ["MUNICIPIO_RESIDENCIA", "UF_RESIDENCIA", "OPCAO_DO_PROCESSO"]);

        apresentacoes["MUNICIPIO_RESIDENCIA"].TipoDeCampo.Should().Be(TipoDeCampo.Municipio);
        apresentacoes["UF_RESIDENCIA"].TipoDeCampo.Should().Be(TipoDeCampo.EscolhaUnica);
        apresentacoes["OPCAO_DO_PROCESSO"].TipoDeCampo.Should().Be(TipoDeCampo.EscolhaUnica);
    }

    [Fact(DisplayName = "A apresentação do dado deixa de fora o código que o catálogo não tem e não repete o código citado mais de uma vez")]
    public void ApresentacaoDos_CodigoAusenteERepetido_SoUmaVezECodigosDoCatalogo()
    {
        DadoCandidato[] catalogo = [Dado("RENDA_DECLARADA"), Dado("IDADE", TipoDoDado.Numerico)];

        Dictionary<string, ApresentacaoDoDado> apresentacoes = VocabularioDoCatalogo.ApresentacaoDos(catalogo, ["RENDA_DECLARADA", "AUSENTE", "IDADE", "RENDA_DECLARADA"]);

        apresentacoes.Keys.Should().Equal("RENDA_DECLARADA", "IDADE");
    }

    [Fact(DisplayName = "Sem códigos citados, não há apresentação")]
    public void ApresentacaoDos_SemCodigos_Vazia()
    {
        VocabularioDoCatalogo.ApresentacaoDos([Dado("RENDA_DECLARADA")], []).Should().BeEmpty();
    }

    private static (DadoCandidato Membro, DadoCandidato Agregado) MembroEAgregadoDeRenda()
    {
        DadoCandidato membro = Dado("CATEGORIA_RENDA_MEMBRO_FAMILIA", TipoDoDado.Opcao, FonteValoresDado.Catalogo, EscopoDado.MembroGrupo);
        membro.AdicionarValorDominio("RURAL", "Rural", 2, ativo: true).IsSuccess.Should().BeTrue();
        membro.AdicionarValorDominio("URBANA", "Urbana", 1, ativo: false).IsSuccess.Should().BeTrue();
        DadoCandidato agregado = CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("CATEGORIAS_RENDA_FAMILIA", "Categorias de renda", "Descrição do dado."),
            "CATEGORIA_RENDA_MEMBRO_FAMILIA",
            new CatalogoDeDados([membro], []),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        return (membro, agregado);
    }

    private static DadoCandidato[] CatalogoVariado() =>
    [
        Dado("SIM_OU_NAO"),
        Dado("NUMERICO", TipoDoDado.Numerico),
        DadoGlobalComValores("CATALOGO", EscopoDado.Candidato, ("RURAL", true), ("URBANA", true)),
        Dado("OPCOES_DO_PROCESSO", TipoDoDado.Opcao, FonteValoresDado.OpcoesDoProcesso),
        Dado("UNIDADES_FEDERATIVAS", TipoDoDado.Opcao, FonteValoresDado.UnidadesFederativas),
        Dado("TEXTO", TipoDoDado.Texto),
        Dado("DO_MEMBRO", escopo: EscopoDado.MembroGrupo),
    ];

    private static DadoCandidato[] CatalogoDeFontes() =>
    [
        Dado("UNIDADES_FEDERATIVAS", TipoDoDado.Opcao, FonteValoresDado.UnidadesFederativas),
        Dado("MUNICIPIOS", TipoDoDado.Opcao, FonteValoresDado.Municipios),
        Dado("CATALOGO", TipoDoDado.Opcao, FonteValoresDado.Catalogo),
        Dado("OPCOES_DO_PROCESSO", TipoDoDado.Opcao, FonteValoresDado.OpcoesDoProcesso),
        Dado("MODALIDADE", TipoDoDado.Opcao, FonteValoresDado.Modalidade),
        Dado("MUNICIPIOS_DO_FADA", TipoDoDado.Opcao, FonteValoresDado.MunicipiosDoFada),
        Dado("TIPOS_DE_DEFICIENCIA", TipoDoDado.Opcao, FonteValoresDado.TiposDeDeficiencia),
        Dado("MUNICIPIOS_PROVA_PRESENCIAL", TipoDoDado.Opcao, FonteValoresDado.MunicipiosProvaPresencial),
        Dado("SIM_OU_NAO"),
    ];

    private static ConteudoDoModelo ConteudoCom(params string[] campos) => ConteudoCom([], campos);

    private static ConteudoDoModelo ConteudoCom(IReadOnlyList<GrupoDoModelo> grupos, params string[] campos) =>
        new(null, [], [.. campos.Select(static campo => ConteudosDoModeloDeTeste.Item(campo))], [], [], grupos);

    private static DadoCandidato DadoGlobalComValores(string codigo, EscopoDado escopo, params (string Codigo, bool Ativo)[] valores)
    {
        DadoCandidato dado = Dado(codigo, TipoDoDado.Opcao, FonteValoresDado.Catalogo, escopo);
        for (int ordem = 0; ordem < valores.Length; ordem++)
        {
            dado.AdicionarValorDominio(valores[ordem].Codigo, valores[ordem].Codigo, ordem + 1, valores[ordem].Ativo).IsSuccess.Should().BeTrue();
        }

        return dado;
    }

    private static DadoCandidato Dado(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        FonteValoresDado? fonte = null,
        EscopoDado escopo = EscopoDado.Candidato,
        string? nome = null) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, nome ?? codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, fonte, dominio == TipoDoDado.Texto ? FormatoTexto.Livre : null, "INSCRICAO", escopo, ClassificacaoDeProtecao.Pessoal, Finalidade, HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
}
