namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O cadastro do agregado sobre grupo repetível (ADR-0138, UNI-REQ-0146): a forma sai do dado de
/// membro, e o catálogo recusa o que não é dado declarado de membro de domínio que agrega, o dado
/// desativado, a proteção mais fraca e a resolução anterior à dele.
/// </summary>
public sealed class AgregadoDoAdministradorTests
{
    private const string Finalidade = "Comprovação da renda familiar.";
    private const HipoteseLegalTratamento Hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;

    [Fact]
    public void CriarAgregado_SobreDadoBooleano_EhExisteBooleanoComVinculoAoDadoDeMembro()
    {
        DadoCandidato membro = DeMembro("MENOR_SOB_GUARDA");

        DadoCandidato agregado = Criar("EXISTE_MENOR_SOB_GUARDA", "MENOR_SOB_GUARDA", membro).Value!;

        agregado.Dominio.Should().Be(TipoDoDado.SimOuNao);
        agregado.Cardinalidade.Should().Be(QuantidadeDeValores.ValorUnico);
        agregado.Escopo.Should().Be(EscopoDado.Candidato);
        agregado.Binding.Should().Be("RESUMO_DE_GRUPO:MENOR_SOB_GUARDA");
        agregado.DadoDeMembroAgregado.Should().Be("MENOR_SOB_GUARDA");
    }

    [Fact]
    public void CriarAgregado_SobreDadoCategorico_EhValoresPresentesComAFonteDoDadoDeMembro()
    {
        DadoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA", TipoDoDado.Opcao);

        DadoCandidato agregado = Criar("CATEGORIAS_RENDA_FAMILIA", "CATEGORIA_RENDA_MEMBRO_FAMILIA", membro).Value!;

        agregado.Dominio.Should().Be(TipoDoDado.Opcao);
        agregado.Cardinalidade.Should().Be(QuantidadeDeValores.VariosValores);
        agregado.FonteValores.Should().Be(FonteValoresDado.OpcoesDoProcesso);
    }

    [Fact]
    public void CriarAgregado_DadoForaDoCatalogo_NaoRepeteCodigo()
    {
        FieldError erro = Criar("AGREGADO", "DADO_DE_TESTE").Errors.Single();

        erro.Field.Should().Be("dadoDeMembro");
        erro.Error.Code.Should().Be(DadoCandidatoErrorCodes.AgregadoSemDadoDeMembro);
        erro.Error.Message.Should().NotContain("DADO_DE_TESTE");
    }

    [Fact]
    public void CriarAgregado_DadoQueNaoEhDeMembro_NaoRepeteCodigo()
    {
        DadoCandidato dado = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("DADO_DE_TESTE", "Dado", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;
        FieldError erro = Criar("AGREGADO", "DADO_DE_TESTE", dado).Errors.Single();

        erro.Field.Should().Be("dadoDeMembro");
        erro.Error.Code.Should().Be(DadoCandidatoErrorCodes.AgregadoSobreDadoQueNaoEhCampoDeGrupo);
        erro.Error.Message.Should().NotContain("DADO_DE_TESTE");
    }

    [Fact]
    public void CriarAgregado_DadoDeMembroDesativado_NomeiaODadoSemRepetirOCodigo()
    {
        DadoCandidato dado = DeMembro("DADO_DE_TESTE", nome: "Renda de cada membro");
        dado.Desativar().IsSuccess.Should().BeTrue();
        FieldError erro = Criar("AGREGADO", "DADO_DE_TESTE", dado).Errors.Single();

        erro.Field.Should().Be("dadoDeMembro");
        erro.Error.Code.Should().Be(VinculoCatalogoErrorCodes.DadoDesativado);
        erro.Error.Message.Should().Be("O dado do candidato 'Renda de cada membro', de membro de grupo, está desativado no catálogo e não aceita vínculo novo.");
    }

    [Theory]
    [InlineData("INEXISTENTE", DadoCandidatoErrorCodes.AgregadoSemDadoDeMembro)]
    [InlineData("RENDA_DECLARADA", DadoCandidatoErrorCodes.AgregadoSobreDadoQueNaoEhCampoDeGrupo)]
    [InlineData("IDADE_DO_MEMBRO", DadoCandidatoErrorCodes.AgregadoSobreDominioQueNaoAgrega)]
    public void CriarAgregado_DadoDeMembroInvalido_Recusa(string dadoDeMembro, string esperado)
    {
        DadoCandidato doCandidato = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("RENDA_DECLARADA", "Renda", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;
        DadoCandidato numerico = DeMembro("IDADE_DO_MEMBRO", TipoDoDado.Numerico);

        Result<DadoCandidato> agregado = Criar("AGREGADO", dadoDeMembro, doCandidato, numerico);

        agregado.Errors.Select(static e => e.Error.Code).Should().Equal(esperado);
    }

    [Fact]
    public void CriarAgregado_SobreDadoDoCandidatoMaisProtegido_RecusaSoPeloEscopo()
    {
        DadoCandidato doCandidato = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado("RENDA_DECLARADA", "Renda", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "HABILITACAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel, Finalidade, Hipotese)).Value!;

        Criar("AGREGADO", "RENDA_DECLARADA", doCandidato).Errors.Select(static e => e.Error.Code)
            .Should().Equal(DadoCandidatoErrorCodes.AgregadoSobreDadoQueNaoEhCampoDeGrupo);
    }

    [Fact]
    public void CriarAgregado_DadoDeMembroDesativado_RecusaVinculoNovo()
    {
        DadoCandidato membro = DeMembro("MENOR_SOB_GUARDA");
        membro.Desativar().IsSuccess.Should().BeTrue();

        Criar("EXISTE_MENOR", "MENOR_SOB_GUARDA", membro).Errors.Select(static e => e.Error.Code)
            .Should().Equal(VinculoCatalogoErrorCodes.DadoDesativado);
    }

    [Fact]
    public void CriarAgregado_ProtecaoMaisFracaQueADoDadoDeMembro_Recusa()
    {
        DadoCandidato membro = DeMembro("MENOR_SOB_GUARDA", classificacao: ClassificacaoDeProtecao.Sensivel);

        Criar("EXISTE_MENOR", "MENOR_SOB_GUARDA", membro).Errors.Select(static e => e.Error.Code)
            .Should().Equal(DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia);
    }

    [Fact]
    public void CriarAgregado_ResolvendoAntesDoDadoDeMembro_Recusa()
    {
        DadoCandidato membro = DeMembro("MENOR_SOB_GUARDA", ponto: "HABILITACAO");
        PrecedenciaFase[] precedencias = [PrecedenciaFase.Criar("INSCRICAO", "HABILITACAO", permiteSobreposicao: false, []).Value!];

        Result<DadoCandidato> agregado = CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("EXISTE_MENOR", "Existe menor", "Descrição do dado."),
            "MENOR_SOB_GUARDA",
            new CatalogoDeDados([membro], precedencias),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese));

        agregado.Errors.Select(static e => e.Error.Code).Should().Equal(DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia);
    }

    [Fact]
    public void CriarAgregado_SemDadoDeMembroENomeVazio_AcumulaSemRecusasDoDominio()
    {
        Result<DadoCandidato> agregado = CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("AGREGADO", " ", "Descrição do dado."),
            "INEXISTENTE",
            new CatalogoDeDados([], []),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese));

        agregado.Errors.Select(static e => e.Field).Should().BeEquivalentTo(["dadoDeMembro", "nome"]);
    }

    [Fact]
    public void CriarAgregado_NomeVazioEDependenciasIncoerentes_AcumulaTodas()
    {
        DadoCandidato membro = DeMembro("MENOR_SOB_GUARDA", ponto: "HABILITACAO", classificacao: ClassificacaoDeProtecao.Sensivel);
        PrecedenciaFase[] precedencias = [PrecedenciaFase.Criar("INSCRICAO", "HABILITACAO", permiteSobreposicao: false, []).Value!];

        Result<DadoCandidato> agregado = CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("EXISTE_MENOR", " ", "Descrição do dado."),
            "MENOR_SOB_GUARDA",
            new CatalogoDeDados([membro], precedencias),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese));

        agregado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
        [
            ("classificacaoProtecao", DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia),
            ("pontoResolucao", DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia),
        ]);
    }

    [Fact]
    public void AdicionarValorDominio_NoAgregado_RecusaPorqueOsValoresSaoDoDadoDeMembro()
    {
        DadoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA", TipoDoDado.Opcao, fonte: FonteValoresDado.Catalogo);
        DadoCandidato agregado = Criar("CATEGORIAS_RENDA_FAMILIA", "CATEGORIA_RENDA_MEMBRO_FAMILIA", membro).Value!;

        agregado.AdicionarValorDominio("RURAL", null, 0, ativo: true).Error!.Code.Should().Be(DadoCandidatoErrorCodes.AgregadoNaoTemValoresProprios);
    }

    [Fact]
    public void CorrigirEReordenarValores_NoAgregado_RecusaPorqueOsValoresSaoDoDadoDeMembro()
    {
        DadoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA", TipoDoDado.Opcao, fonte: FonteValoresDado.Catalogo);
        DadoCandidato agregado = Criar("CATEGORIAS_RENDA_FAMILIA", "CATEGORIA_RENDA_MEMBRO_FAMILIA", membro).Value!;

        agregado.CorrigirValor("RURAL", "Rural", null).Error!.Code.Should().Be(DadoCandidatoErrorCodes.AgregadoNaoTemValoresProprios);
        agregado.ReordenarValores([]).Error!.Code.Should().Be(DadoCandidatoErrorCodes.AgregadoNaoTemValoresProprios);
    }

    [Fact]
    public void RegraSobreAgregadoCategorico_UsaOsValoresDoDadoDeMembro()
    {
        DadoCandidato membro = DeMembroCategoricoComValorRural();
        DadoCandidato agregado = AgregadoDeCategorias(membro);

        Result resultado = DefinirRegraQueCitaRural(membro, agregado);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        VocabularioDoCatalogo.ParaRegras([membro, agregado])["CATEGORIAS_RENDA_FAMILIA"].Valores.Select(static v => v.Codigo).Should().Equal("RURAL");
    }

    [Fact]
    public void RegraSobreAgregado_CitandoValorDesativadoNoDadoDeMembro_Recusa()
    {
        DadoCandidato membro = DeMembroCategoricoComValorRural();
        membro.DesativarValor("RURAL").IsSuccess.Should().BeTrue();
        DadoCandidato agregado = AgregadoDeCategorias(membro);

        Result resultado = DefinirRegraQueCitaRural(membro, agregado);

        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(DadoCandidatoErrorCodes.RegraCitaValorDesativado);
    }

    [Fact(DisplayName = "O modelo leva os agregados do catálogo cujo dado de membro é campo de um grupo dele, com a operação do domínio do membro")]
    public void AgregadosDosGrupos_SoOsQueAgregamCampoDeGrupoDoModelo()
    {
        DadoCandidato membro = DeMembro("MENOR_SOB_GUARDA");
        DadoCandidato foraDoModelo = DeMembro("TRABALHA_NO_CAMPO");
        DadoCandidato agregado = Criar("EXISTE_MENOR_SOB_GUARDA", "MENOR_SOB_GUARDA", membro).Value!;
        DadoCandidato outro = Criar("EXISTE_TRABALHADOR_RURAL", "TRABALHA_NO_CAMPO", foraDoModelo).Value!;
        GrupoDoModelo familia = ComposicaoFamiliarComMenorSobGuarda();

        IReadOnlyList<Regras.Formularios.DefinicaoAgregado> agregados = VocabularioDoCatalogo.AgregadosDosGrupos([membro, foraDoModelo, agregado, outro], [familia]);

        agregados.Should().ContainSingle().Which.Should().Be(new Regras.Formularios.DefinicaoAgregado(
            "EXISTE_MENOR_SOB_GUARDA", "COMPOSICAO_FAMILIAR", "MENOR_SOB_GUARDA", Regras.Formularios.OperacaoAgregado.Existe));
    }

    private static GrupoDoModelo ComposicaoFamiliarComMenorSobGuarda() => new(
        "COMPOSICAO_FAMILIAR", 0, "DADOS", "Composição familiar", new Regras.Formularios.OcorrenciasDoGrupo(0, null, IncluiCandidato: false),
        new Regras.Formularios.ExibicaoEObrigatoriedade(null, Regras.Formularios.Obrigatoriedade.Nunca),
        [new ItemDoModelo(
            "MENOR_SOB_GUARDA",
            0,
            null,
            new Regras.Formularios.ApresentacaoDoCampo("Menor sob guarda", TipoDeCampo.SimOuNao),
            null,
            new Regras.Formularios.RegrasDoCampo(null, Regras.Formularios.Obrigatoriedade.Sempre, []))]);

    private static DadoCandidato DeMembroCategoricoComValorRural()
    {
        DadoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA", TipoDoDado.Opcao, ponto: "INSCRICAO", fonte: FonteValoresDado.Catalogo);
        membro.AdicionarValorDominio("RURAL", "Trabalho rural", 0, ativo: true).IsSuccess.Should().BeTrue();
        return membro;
    }

    private static DadoCandidato AgregadoDeCategorias(DadoCandidato membro) =>
        CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado("CATEGORIAS_RENDA_FAMILIA", "Categorias de renda", "Descrição do dado."),
            "CATEGORIA_RENDA_MEMBRO_FAMILIA",
            new CatalogoDeDados([membro], []),
            new DefinicaoDoDado(null, null, null, null, "INSCRICAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;

    private static Result DefinirRegraQueCitaRural(DadoCandidato membro, DadoCandidato agregado)
    {
        DadoCandidato derivado = CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado("TEM_RENDA_RURAL", "Tem renda rural", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, null, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;
        RegraDerivacao regra = RegraDerivacao.CriarBooleana(PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("CATEGORIAS_RENDA_FAMILIA", Operador.AlgumDe, System.Text.Json.JsonSerializer.SerializeToElement(new[] { "RURAL" })).Value!)]).Value!);

        return derivado.DefinirRegrasPadrao([regra], new CatalogoDeDados([membro, agregado, derivado], []));
    }

    private static Result<DadoCandidato> Criar(string codigo, string dadoDeMembro, params DadoCandidato[] catalogo) =>
        CriacaoDoDado.CriarAgregadoDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            dadoDeMembro,
            new CatalogoDeDados(catalogo, []),
            new DefinicaoDoDado(null, null, null, null, "HABILITACAO", null, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese));

    private static DadoCandidato DeMembro(
        string codigo,
        TipoDoDado dominio = TipoDoDado.SimOuNao,
        string ponto = "HABILITACAO",
        ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal,
        FonteValoresDado fonte = FonteValoresDado.OpcoesDoProcesso,
        string? nome = null) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, nome ?? codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, dominio == TipoDoDado.Opcao ? fonte : null, null, ponto, EscopoDado.MembroGrupo, classificacao, Finalidade, Hipotese)).Value!;
}
