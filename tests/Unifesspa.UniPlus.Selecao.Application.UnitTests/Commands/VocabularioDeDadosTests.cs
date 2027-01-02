namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Texto, data e endereço nunca são citados em regra configurada (ADR-0136): o dado pessoal não
/// entra no edital congelado. O endereço entra só pelos derivados de residência, e a data, por um
/// derivado relativo à data de referência.
/// </summary>
public sealed class VocabularioDeDadosTests
{
    [Theory(DisplayName = "Dado de texto, data ou endereço fica fora do vocabulário citável")]
    [InlineData(TipoDoDado.Texto)]
    [InlineData(TipoDoDado.Data)]
    [InlineData(TipoDoDado.Endereco)]
    public void Classificar_DominioNaoCitavel_Nulo(TipoDoDado dominio) =>
        VocabularioDeDados.Classificar(new DadoCandidatoView(
            Guid.CreateVersion7(), "DADO_PESSOAL", "Dado pessoal", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(dominio), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            ValoresDominio: null, "INSCRICAO", "CAMPO_FORMULARIO:DADO_PESSOAL", ValoresDominioDeclarados: null, FonteValores: null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
        { Dependencias = [] })
            .Should().BeNull();

    [Fact(DisplayName = "UF e município de residência são citáveis: a UF entre as 27 siglas, o município pelo código IBGE bem formado")]
    public void DominiosDinamicos_DerivadosDeResidencia()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("PS Residência", OrigemCandidatos.InscricaoPropria);

        VocabularioDeDados.Classificar(Derivado("UF_RESIDENCIA", FonteValoresDado.UnidadesFederativas)).Should().Be(TipoDominioDado.CategoricoDinamico);
        VocabularioDeDados.Classificar(Derivado("MUNICIPIO_RESIDENCIA", FonteValoresDado.Municipios)).Should().Be(TipoDominioDado.CategoricoDinamico);

        Dictionary<string, DominioDeValores> dominios = VocabularioDeDados.DominiosDinamicos(
            processo, [Derivado("UF_RESIDENCIA", FonteValoresDado.UnidadesFederativas), Derivado("MUNICIPIO_RESIDENCIA", FonteValoresDado.Municipios)]);

        dominios["UF_RESIDENCIA"].Contem("PA").Should().BeTrue();
        dominios["UF_RESIDENCIA"].Contem("XX").Should().BeFalse();
        dominios["MUNICIPIO_RESIDENCIA"].Contem("1504208").Should().BeTrue();
        dominios["MUNICIPIO_RESIDENCIA"].Contem("9904208").Should().BeFalse("não há UF com prefixo 99");
        dominios["MUNICIPIO_RESIDENCIA"].Contem("150420").Should().BeFalse("o código IBGE de município tem sete dígitos");
    }

    [Fact(DisplayName = "A recusa do valor fora da oferta do processo nomeia o valor e orienta ofertá-lo no processo")]
    public void Recusa_ValorForaDaOfertaDoProcesso_OrientaAOferta()
    {
        DadoCandidatoView condicao = Derivado("CONDICAO_ATENDIMENTO", FonteValoresDado.OpcoesDoProcesso);

        Result recusa = ValidarCondicao(Processo(), condicao, "OUTRA_CONDICAO");

        recusa.Error!.Message.Should().Be(
            "O valor 'OUTRA_CONDICAO' da condição sobre 'CONDICAO_ATENDIMENTO' não está entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição.");
    }

    [Fact(DisplayName = "A recusa da UF que não existe nomeia o valor sem mandar ofertá-lo, porque a UF não vem do processo")]
    public void Recusa_UfInexistente_SemOrientarOferta()
    {
        DadoCandidatoView uf = Derivado("UF_RESIDENCIA", FonteValoresDado.UnidadesFederativas);

        Result recusa = ValidarCondicao(Processo(), uf, "XX");

        recusa.Error!.Message.Should().Be("O valor 'XX' da condição sobre 'UF_RESIDENCIA' não é um valor admitido para o dado.");
    }

    /// <summary>A condição "dado igual a valor", validada com o domínio que o processo dá ao dado.</summary>
    private static Result ValidarCondicao(ProcessoSeletivo processo, DadoCandidatoView dado, string valor)
    {
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(StringComparer.Ordinal)
        {
            [dado.Codigo] = DescritorDadoCandidato.Criar(dado.Codigo, VocabularioDeDados.Classificar(dado)!.Value, null).Value!,
        };
        CondicaoDnf condicao = CondicaoDnf.Criar(dado.Codigo, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        return PredicadoDnfValidador.Validar(
            predicado, vocabulario, null, VocabularioDeDados.DominiosDinamicos(processo, [dado]));
    }

    private static DadoCandidatoView Derivado(string codigo, FonteValoresDado fonte) => new(
        Guid.CreateVersion7(), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ValoresDominio: null, "INSCRICAO", $"ATRIBUTO_CANDIDATO:{codigo}", ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(fonte), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    [Fact(DisplayName = "O domínio de contribuição de uma regra segue a fonte: valores do processo, ou todos os do catálogo")]
    public void DominioDeContribuicao_PelaFonte()
    {
        DadoCandidatoView global = DadoDeFormaDeConclusao();
        Dictionary<string, DominioDeValores> dinamicos = new(StringComparer.Ordinal)
        {
            ["MODALIDADE"] = DominioDeValores.Enumerado(["AC", "LB_PPI"]),
        };

        VocabularioDeDados.DominioDeContribuicao(global, dinamicos)
            .Should().BeEquivalentTo(["REGULAR", "EJA"], "o desativado é recusado como vínculo novo, não como fora do domínio");
        VocabularioDeDados.DominioDeContribuicao(Derivado("MODALIDADE", FonteValoresDado.Modalidade), dinamicos)
            .Should().BeEquivalentTo(["AC", "LB_PPI"]);
    }

    private static DadoCandidatoView DadoDeFormaDeConclusao() => new(
            Guid.CreateVersion7(), "FORMA_CONCLUSAO", "Forma de conclusão", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
            ["REGULAR", "EJA"], "INSCRICAO", "REGRA_DE_CALCULO:FORMA_CONCLUSAO",
            [new DadoValorDominioViewItem("REGULAR", "Regular", 0, true), new DadoValorDominioViewItem("EJA", "EJA", 1, false)],
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    [Fact(DisplayName = "O agregado é resolvido pelo processo quando o dado de membro é campo de um grupo dele")]
    public void QueOProcessoResolve_AgregadoDeCampoDeGrupo_Incluido()
    {
        ProcessoSeletivo processo = Processo();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("COMPOSICAO", 0)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(DadoColetadoDeTeste.Coletando("CATEGORIA_RENDA_MEMBRO_FAMILIA", 0)
                .ComRotulo("Categoria de renda")
                .DoTipo(TipoDeCampo.EscolhaUnica)
                .ComObrigatoriedade(Obrigatoriedade.Sempre)
                .Construir())
            .Construir();
        processo.DefinirItens([], grupos: [grupo], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        VocabularioDeDados.QueOProcessoResolve(processo, [Agregado("CATEGORIAS_RENDA_FAMILIA", "CATEGORIA_RENDA_MEMBRO_FAMILIA"), Agregado("SOB_GUARDA_NA_FAMILIA", "MENOR_SOB_GUARDA")], OrigemNoDocumento.Identidade)
            .Should().BeEquivalentTo(["CATEGORIAS_RENDA_FAMILIA"], "o dado de membro do outro agregado não é campo de grupo do processo");
    }

    [Fact(DisplayName = "O dado declarado que só o arquivo importado traz não é resolvido pelo processo, mesmo com a importação declarada")]
    public void QueOProcessoResolve_DadoSoDoArquivoImportado_Fora()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("PS Importado", OrigemCandidatos.ImportacaoExterna);
        processo.DefinirImportacaoDoResultado([new("RELATORIO_DE_TESTE", "v1")], null).IsSuccess.Should().BeTrue();

        VocabularioDeDados.QueOProcessoResolve(processo, [Declarado("DADO_SO_DO_ARQUIVO")], OrigemNoDocumento.Identidade)
            .Should().NotContain("DADO_SO_DO_ARQUIVO");
    }

    private static DadoCandidatoView Declarado(string codigo) => new(
        Guid.CreateVersion7(), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ValoresDominio: null, "HABILITACAO", $"CAMPO_FORMULARIO:{codigo}", ValoresDominioDeclarados: null, FonteValores: null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    [Fact(DisplayName = "As opções do processo de um agregado são as do dado de membro")]
    public void DominiosDinamicos_AgregadoComOpcoesDoProcesso_OpcoesDoMembro()
    {
        ProcessoSeletivo processo = Processo();
        processo.DefinirOpcoesSemLimites(
            "CATEGORIA_RENDA_MEMBRO_FAMILIA", [OpcaoDoDado.Criar("CATEGORIA_RENDA_MEMBRO_FAMILIA", "RURAL", "Trabalhador rural", 0).Value!])
            .IsSuccess.Should().BeTrue();

        VocabularioDeDados.DominiosDinamicos(processo, [Agregado("CATEGORIAS_RENDA_FAMILIA", "CATEGORIA_RENDA_MEMBRO_FAMILIA")])["CATEGORIAS_RENDA_FAMILIA"]
            .Contem("RURAL").Should().BeTrue();
    }

    private static ProcessoSeletivo Processo() => ProcessoSeletivo.Criar(
        "PS Agregado", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static DadoCandidatoView Agregado(string codigo, string membro) => new(
        Guid.CreateVersion7(), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
        ValoresDominio: null, "HABILITACAO", $"RESUMO_DE_GRUPO:{membro}", ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    [Fact(DisplayName = "Os dados cujos valores são modalidades são escolhidos pela fonte, não pelo código")]
    public void ComValoresDeModalidade_PelaFonte()
    {
        DadosDeModalidade dados = VocabularioDeDados.ComValoresDeModalidade(
            [Derivado("GRUPO_DE_COTA", FonteValoresDado.Modalidade), Derivado("MODALIDADE", FonteValoresDado.Catalogo), Derivado("UF_RESIDENCIA", FonteValoresDado.UnidadesFederativas)]);

        dados.Codigos.Should().BeEquivalentTo(["GRUPO_DE_COTA"]);
    }

    [Fact(DisplayName = "O nome de cada dado do catálogo acompanha os dados de modalidade, e o dado fora do catálogo não tem nome")]
    public void ComValoresDeModalidade_LevaOsNomesDoCatalogo()
    {
        DadosDeModalidade dados = VocabularioDeDados.ComValoresDeModalidade(
            [Derivado("UF_RESIDENCIA", FonteValoresDado.UnidadesFederativas) with { Nome = "Estado de residência" }]);

        dados.NomeDoDado("UF_RESIDENCIA").Should().Be("Estado de residência");
        dados.NomeDoDado("DADO_FORA_DO_CATALOGO").Should().BeNull();
    }
}
