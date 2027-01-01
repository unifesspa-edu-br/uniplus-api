namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.ConsultaAdministrativaDeTeste;

/// <summary>
/// Como cada item sai na resposta administrativa: o rótulo, a descrição, o tipo, o componente e o valor vêm do que o
/// processo congelou, e o derivado, a opção, a UF e o município saem no formato do contrato.
/// </summary>
public sealed class ObterInscricaoAdministrativaMontagemDosItensTests
{
    [Fact(DisplayName = "A ajuda do formulário e o nome do catálogo não saem no contrato administrativo: rótulo e descrição vêm do que o processo congelou")]
    public async Task Item_TrazRotuloEDescricaoCongelados_SemAjuda()
    {
        InscricaoAdministrativaDeTeste cenario = ComAjudaEDescricao();

        InscricaoAdministrativaDto dto = await ConsultarDto(cenario, ComDadosPessoais());

        ItemDeRespostaDto item = ItensDe(dto).Single();
        item.Rotulo.Should().Be("Rótulo de NOME");
        item.Descricao.Should().Be("Nome civil do candidato");
        item.Tipo.Codigo.Should().Be("TEXTO");
        item.Componente.Codigo.Should().Be("PADRAO");
        JsonSerializer.Serialize(dto).Should().NotContain("Digite o nome");
    }

    [Fact(DisplayName = "O componente declarado no cadastro e congelado sai pelo código do contrato")]
    public async Task Componente_Declarado_SaiPeloCodigo()
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("RENDA_FAMILIAR_PER_CAPITA", "PESSOAL", TipoDeCampo.Numero, JsonSerializer.SerializeToElement(1234.56m), new MetadadosDoDadoDeTeste
            {
                Componente = "MOEDA",
            });

        InscricaoAdministrativaDto dto = await ConsultarDto(cenario, ComDadosPessoais());

        ItemDeRespostaDto renda = ItensDe(dto).Single();
        renda.Componente.Codigo.Should().Be("MOEDA");
        renda.Tipo.Codigo.Should().Be("NUMERO");
        renda.Valor!.Value.GetString().Should().Be("1234.56", "o número sai como texto decimal exato");
    }

    [Fact(DisplayName = "Opção de seleção única sai como código e rótulo")]
    public async Task Opcao_SaiComCodigoERotulo()
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("COR_RACA", "PESSOAL", TipoDeCampo.EscolhaUnica, Texto("PARDA"));

        InscricaoAdministrativaDto dto = await ConsultarDto(cenario, ComDadosPessoais());

        ItemDeRespostaDto item = ItensDe(dto).Single();
        item.Tipo.Codigo.Should().Be("OPCAO");
        item.Valor!.Value.GetProperty("codigo").GetString().Should().Be("PARDA");
    }

    [Theory(DisplayName = "A opção usa o rótulo congelado com qualquer componente")]
    [InlineData(null, "PADRAO")]
    [InlineData("SITUACAO", "SITUACAO")]
    public async Task Opcao_ComponenteDeExibicao_PreservaValorCongelado(string? componente, string codigoComponente)
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("SITUACAO_TESTE", "PESSOAL", TipoDeCampo.EscolhaUnica, Texto("EM_ANALISE"), new MetadadosDoDadoDeTeste { Componente = componente })
            .OpcaoCongelada("SITUACAO_TESTE", "EM_ANALISE", "Em análise");

        ItemDeRespostaDto item = ItensDe(await ConsultarDto(cenario, ComDadosPessoais())).Single();

        item.Tipo.Codigo.Should().Be("OPCAO");
        item.Componente.Codigo.Should().Be(codigoComponente);
        item.Valor!.Value.GetRawText().Should().Be("{\"codigo\":\"EM_ANALISE\",\"rotulo\":\"Em an\\u00E1lise\"}");
    }

    [Theory(DisplayName = "A UF sai pelo nome da lista fixa, venha o valor como sigla ou como código IBGE, ainda que a versão tenha congelado só a sigla")]
    [InlineData("PA")]
    [InlineData("15")]
    public async Task Uf_SaiPeloNome(string valor)
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("NATURALIDADE_UF", "PESSOAL", TipoDeCampo.EscolhaUnica, Texto(valor), new MetadadosDoDadoDeTeste
            {
                OrigemValores = OrigemValoresColeta.UnidadesFederativas,
            });

        InscricaoAdministrativaDto dto = await ConsultarDto(cenario, ComDadosPessoais());

        JsonElement uf = ItensDe(dto).Single().Valor!.Value;
        uf.GetProperty("codigo").GetString().Should().Be(valor);
        uf.GetProperty("rotulo").GetString().Should().Be("Pará");
    }

    [Fact(DisplayName = "O município gravado sai com o nome conferido no envio, na resposta, no subitem de grupo e no derivado, sem consulta ao Geo")]
    public async Task Municipio_SaiComONomeGravado()
    {
        JsonElement salvador = ValorDeMunicipio.Gravado("2927408", "Salvador");

        InscricaoAdministrativaDto dto = await ConsultarDto(CenarioComMunicipio(salvador), ComDadosPessoais());

        SecaoDaInscricaoDto secao = dto.Secoes.Single();
        secao.Itens.Single().Valor!.Value.GetRawText().Should().Be(salvador.GetRawText());
        RotuloDe(secao.Grupos.Single().Ocorrencias.Single().Itens.Single()).Should().Be("Salvador");
        RotuloDe(dto.Derivados.Single()).Should().Be("Salvador");
    }

    [Fact(DisplayName = "Dado derivado sai pelo nome, pela classificação e pelo tipo que a publicação congelou; o derivado sem aprovação fica de fora")]
    public async Task Derivado_SaiPeloQueAPublicacaoCongelou()
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Derivado("MODALIDADE", "Modalidade de concorrência", TipoDoDado.Opcao, "INTERNO", Texto("AC_PCD"));
        DecisoesDeAcessoDeTeste diogo = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosInternosConsultar);

        InscricaoAdministrativaDto dto = await ConsultarDto(cenario, diogo);

        ItemDeRespostaDto modalidade = dto.Derivados.Should().ContainSingle().Subject;
        modalidade.Rotulo.Should().Be("Modalidade de concorrência");
        modalidade.Tipo.Codigo.Should().Be("OPCAO");
    }

    [Fact(DisplayName = "A seção sai com o título que o formulário do processo congelou; a seção que a versão não tem sai sem título")]
    public async Task Secao_SaiComOTituloCongelado()
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("NOME", "PESSOAL", TipoDeCampo.Texto, Texto("Fernanda"), secao: "DADOS", ordem: 0)
            .Dado("ANTIGO", "PESSOAL", TipoDeCampo.Texto, Texto("a"), secao: "SECAO_QUE_A_VERSAO_NAO_TEM", ordem: 1);

        InscricaoAdministrativaDto dto = await ConsultarDto(cenario, ComDadosPessoais());

        dto.Secoes.Single(static s => s.Codigo == "DADOS").Titulo.Should().Be("Dados");
        dto.Secoes.Single(static s => s.Codigo == "SECAO_QUE_A_VERSAO_NAO_TEM").Titulo.Should().BeNull();
    }

    [Fact(DisplayName = "Pergunta, grupo e pergunta seguinte saem com a ordem do formulário, também depois do filtro de permissões")]
    public async Task Ordem_SaiNaSecaoEPermaneceDepoisDoFiltroDePermissoes()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComOrdemNaSecao();

        SecaoDaInscricaoDto completa = (await ConsultarDto(cenario, ComDadosPessoaisESensiveis())).Secoes.Single();
        SecaoDaInscricaoDto filtrada = (await ConsultarDto(cenario, ComDadosPessoais())).Secoes.Single();

        completa.Itens.Select(static i => i.Ordem).Should().Equal(0, 2);
        completa.Grupos.Select(static g => g.Ordem).Should().Equal(1);
        filtrada.Itens.Select(static i => i.Ordem).Should().Equal(2);
        filtrada.Grupos.Select(static g => g.Ordem).Should().Equal(1);
    }

    [Fact(DisplayName = "O subitem do grupo traz a posição dele dentro do grupo")]
    public async Task Subitem_TrazAOrdemDentroDoGrupo()
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Grupo(GrupoComDoisCampos(), new OcorrenciaDeGrupoInscricao("membro-1", RespostasDoGrupo()));

        SecaoDaInscricaoDto secao = (await ConsultarDto(cenario, ComDadosPessoais())).Secoes.Single();

        secao.Grupos.Single().Ocorrencias.Single().Itens.Select(static i => (i.DadoCodigo, i.Ordem))
            .Should().Equal(("GRAU_PARENTESCO", 0), ("NOME_MEMBRO", 1));
    }

    [Fact(DisplayName = "O dado calculado sai sem a propriedade ordem, porque não tem posição no formulário")]
    public async Task DadoCalculado_Serializado_NaoTemAPropriedadeOrdem()
    {
        InscricaoAdministrativaDeTeste cenario = new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Derivado("MODALIDADE", "Modalidade de concorrência", TipoDoDado.Opcao, "PESSOAL", Texto("AC_PCD"));

        InscricaoAdministrativaDto dto = await ConsultarDto(cenario, ComDadosPessoais());

        ItemDeRespostaDto derivado = dto.Derivados.Should().ContainSingle().Subject;
        derivado.Ordem.Should().BeNull();
        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(derivado, JsonSerializerOptions.Web));
        json.RootElement.TryGetProperty("ordem", out _).Should().BeFalse("o dado calculado não tem posição no formulário");
    }

    private static InscricaoAdministrativaDeTeste CenarioComOrdemNaSecao() =>
        new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("SENSIVEL_PRIMEIRA", "SENSIVEL", TipoDeCampo.Texto, Texto("primeira"), ordem: 0)
            .Dado("PESSOAL_TERCEIRA", "PESSOAL", TipoDeCampo.Texto, Texto("terceira"), ordem: 2)
            .Grupo(GrupoComDoisCampos(), new OcorrenciaDeGrupoInscricao("membro-1", RespostasDoGrupo()));

    private static GrupoColetado GrupoComDoisCampos() =>
        GrupoColetadoDeTeste.Agrupando("MEMBROS", 1)
            .NaSecao("DADOS")
            .ComRotulo("Membros")
            .ComOcorrencias(0, null)
            .ComCampos(
                DadoColetadoDeTeste.Coletando("NOME_MEMBRO", 1).ComRotulo("Nome do membro").DeTexto("LIVRE").Construir(),
                DadoColetadoDeTeste.Coletando("GRAU_PARENTESCO", 0).ComRotulo("Grau de parentesco").DeTexto("LIVRE").Construir())
            .Construir();

    private static Dictionary<string, JsonElement> RespostasDoGrupo() => new(StringComparer.Ordinal)
    {
        ["NOME_MEMBRO"] = Texto("Ana"),
        ["GRAU_PARENTESCO"] = Texto("MAE"),
    };

    private static DecisoesDeAcessoDeTeste ComDadosPessoais() =>
        new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);

    private static DecisoesDeAcessoDeTeste ComDadosPessoaisESensiveis() =>
        new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar, PermissaoSelecao.DadosSensiveisConsultar);

    private static string? RotuloDe(ItemDeRespostaDto item) => item.Valor!.Value.GetProperty("rotulo").GetString();

    private static InscricaoAdministrativaDeTeste CenarioComMunicipio(JsonElement salvador) =>
        new InscricaoAdministrativaDeTeste(PersonasDeTeste.ErickIsaacRamos)
            .Dado("NATURALIDADE_MUNICIPIO", "PESSOAL", TipoDeCampo.Municipio, salvador, new MetadadosDoDadoDeTeste
            {
                Restricoes = [new MunicipiosDaUf("NATURALIDADE_UF")],
            })
            .Grupo(GrupoDeLocais(), new OcorrenciaDeGrupoInscricao("local-1", new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["LOCAL_MUNICIPIO"] = salvador }))
            .Derivado("MUNICIPIO_RESIDENCIA", "Município de residência", TipoDoDado.Opcao, "PESSOAL", salvador);

    private static GrupoColetado GrupoDeLocais() =>
        GrupoColetadoDeTeste.Agrupando("LOCAIS", 1)
            .NaSecao("DADOS")
            .ComRotulo("Locais")
            .ComOcorrencias(0, null)
            .ComCampos(DadoColetadoDeTeste.Coletando("LOCAL_MUNICIPIO", 0)
                .ComRotulo("Município do local")
                .DoTipo(TipoDeCampo.Municipio)
                .ComCopia(ProtecaoDoDadoDeTeste.Copia() with { HipoteseLegal = InscricaoAdministrativaDeTeste.Hipotese, Descricao = "Município do local" })
                .ComRestricoes(new MunicipiosDaUf("NATURALIDADE_UF"))
                .Construir())
            .Construir();
    private static InscricaoAdministrativaDeTeste ComAjudaEDescricao()
    {
        return new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond)
            .Dado("NOME", "PESSOAL", TipoDeCampo.Texto, Texto("Fernanda"), new MetadadosDoDadoDeTeste
            {
                Ajuda = "Digite o nome como no documento",
                Descricao = "Nome civil do candidato",
            });
    }
}
