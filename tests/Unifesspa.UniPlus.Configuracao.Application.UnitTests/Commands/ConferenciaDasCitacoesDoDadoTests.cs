namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios.CatalogoDeDadosBuilder;

/// <summary>
/// A conferência das citações recusa só o que a alteração da definição do dado faz deixar de valer
/// nas regras padrão de outros derivados, nos agregados, nos modelos de formulário e nas regras de
/// aplicabilidade de modalidade (ADR-0136). O catálogo anterior e o posterior vêm de duas
/// montagens independentes; a alteração entra só na posterior.
/// </summary>
public sealed class ConferenciaDasCitacoesDoDadoTests
{
    private static readonly DefinicaoDoDado Categorica = Definicao(TipoDoDado.Opcao, FonteValoresDado.Catalogo);

    [Fact(DisplayName = "Alteração que não deixa de valer nenhuma citação não gera recusa")]
    public void Conferir_SemCitacaoQuebrada_NaoRecusa()
    {
        List<FieldError> erros = Conferir(new CatalogoDeDadosBuilder(), "CERTIFICADO", Definicao(TipoDoDado.SimOuNao, ponto: "HABILITACAO"));

        erros.Should().BeEmpty();
    }

    [Fact(DisplayName = "Domínio novo que o modelo de formulário não comporta é recusado, listando o modelo")]
    public void Conferir_QuebraModelo_RecusaListandoOModelo()
    {
        List<FieldError> erros = Conferir(new CatalogoDeDadosBuilder(), "CERTIFICADO", Categorica);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.modelos.HABILITACAO_MEDICINA" && e.Error.Code == DadoCandidatoErrorCodes.AlteracaoQuebraModeloDeFormulario);
    }

    [Fact(DisplayName = "Domínio novo que a regra padrão de outro derivado não comporta é recusado, listando o derivado")]
    public void Conferir_QuebraRegraPadraoDeOutroDerivado_RecusaListandoODerivado()
    {
        List<FieldError> erros = Conferir(new CatalogoDeDadosBuilder(), "RENDA", Categorica);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.regrasPadrao.PERFIL" && e.Error.Code == DadoCandidatoErrorCodes.AlteracaoQuebraRegraPadraoDeOutroDado);
    }

    [Fact(DisplayName = "Fonte nova do dado de membro que o agregado não acompanha é recusada, listando o agregado")]
    public void Conferir_QuebraAgregado_RecusaListandoOAgregado()
    {
        DefinicaoDoDado fonteNova = Definicao(TipoDoDado.Opcao, FonteValoresDado.OpcoesDoProcesso, escopo: EscopoDado.MembroGrupo);

        List<FieldError> erros = Conferir(new CatalogoDeDadosBuilder(), "CATEGORIA_RENDA_MEMBRO_FAMILIA", fonteNova);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.agregados.CATEGORIAS_RENDA" && e.Error.Code == DadoCandidatoErrorCodes.AlteracaoQuebraAgregadoDoDado);
    }

    [Fact(DisplayName = "Domínio novo que a regra de aplicabilidade de uma modalidade não comporta é recusado, listando a modalidade")]
    public void Conferir_QuebraRegraDeAplicabilidade_RecusaListandoAModalidade()
    {
        List<FieldError> erros = Conferir(new CatalogoDeDadosBuilder(), "INDIGENA", Categorica);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.modalidades.AC_I" && e.Error.Code == DadoCandidatoErrorCodes.AlteracaoQuebraRegraDeAplicabilidade);
    }

    [Fact(DisplayName = "Dado citado duas vezes pela mesma regra de aplicabilidade gera uma recusa só")]
    public void Conferir_DadoRepetidoQuePassaASerPosterior_RecusaModalidadeUmaVez()
    {
        List<FieldError> erros = Conferir(
            new CatalogoDeDadosBuilder(), "CONCORRER_PPI", Definicao(TipoDoDado.SimOuNao, ponto: "RESULTADO_FINAL"),
            modalidades: [CitacoesDoDadoBuilder.ModalidadeQueCitaDuasVezes()]);

        FieldError erro = erros.Should().ContainSingle().Which;
        erro.Field.Should().Be("citacoes.modalidades.LI_PPI");
        erro.Error.Code.Should().Be(DadoCandidatoErrorCodes.AlteracaoQuebraRegraDeAplicabilidade);
        erro.Error.Message.Split("O dado só é conhecido", StringSplitOptions.None).Should().HaveCount(2);
    }

    [Fact(DisplayName = "Modelo de formulário inativo também é conferido")]
    public void Conferir_QuebraModeloInativo_Recusa()
    {
        List<FieldError> erros = Conferir(
            new CatalogoDeDadosBuilder(), "CERTIFICADO", Categorica, modelos: [CitacoesDoDadoBuilder.ModeloInativo()]);

        erros.Should().ContainSingle().Which.Field.Should().Be("citacoes.modelos.HABILITACAO_MEDICINA");
    }

    [Fact(DisplayName = "Agregado que já resolvia antes do membro não trava a alteração que não o causa")]
    public void Conferir_AgregadoJaQuebradoAntes_NaoRecusa()
    {
        CatalogoDeDadosBuilder montagem = new CatalogoDeDadosBuilder()
            .ComMembroDeCategoriaResolvidoEm("HABILITACAO").ComPrecedencia("INSCRICAO", "HABILITACAO");
        DefinicaoDoDado outraFinalidade = Definicao(
            TipoDoDado.Opcao, FonteValoresDado.Catalogo, "HABILITACAO", EscopoDado.MembroGrupo, "Outra finalidade.");

        List<FieldError> erros = Conferir(montagem, "CATEGORIA_RENDA_MEMBRO_FAMILIA", outraFinalidade);

        erros.Should().BeEmpty();
    }

    [Fact(DisplayName = "Modelo que já recusa a precondição por causa de outro dado não esconde a recusa que a alteração causa")]
    public void Conferir_ModeloJaRecusadoPorOutroDado_RecusaACausaDaAlteracao()
    {
        CatalogoDeDadosBuilder montagem = new CatalogoDeDadosBuilder().ComDadoDeOpcao("SEM_VALORES", FonteValoresDado.Catalogo);

        List<FieldError> erros = Conferir(
            montagem, "OPTOU", Categorica,
            modelos: [CitacoesDoDadoBuilder.ModeloComPrecondicaoSobre("OPTOU", "SEM_VALORES")], modalidades: []);

        FieldError citacao = erros.Should().ContainSingle().Which;
        citacao.Field.Should().Be("citacoes.modelos.HABILITACAO_MEDICINA");
        citacao.Error.Message.Should().Contain("O dado 'OPTOU' não pertence ao vocabulário fechado.");
    }

    private static List<FieldError> Conferir(
        CatalogoDeDadosBuilder montagem,
        string codigo,
        DefinicaoDoDado definicao,
        IReadOnlyList<ModeloFormulario>? modelos = null,
        IReadOnlyList<Modalidade>? modalidades = null)
    {
        CatalogoDeDados antes = montagem.Construir();
        CatalogoDeDados depois = montagem.Construir();
        Result alteracao = depois.Dados.Single(f => f.Codigo == codigo).AlterarDefinicao(definicao, depois);
        alteracao.IsSuccess.Should().BeTrue(alteracao.Error?.Message);

        return ConferenciaDasCitacoesDoDado.Conferir(
            codigo, antes, depois, modelos ?? [CitacoesDoDadoBuilder.ModeloComCertificado()], modalidades ?? [CitacoesDoDadoBuilder.ModalidadeQueCitaOptou()]);
    }
}
