namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.FatosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios.CatalogoDeFatosBuilder;

/// <summary>
/// A conferência das citações recusa só o que a alteração da definição do fato faz deixar de valer
/// nas regras padrão de outros derivados, nos agregados, nos modelos de formulário e nas regras de
/// aplicabilidade de modalidade (ADR-0136). O catálogo anterior e o posterior vêm de duas
/// montagens independentes; a alteração entra só na posterior.
/// </summary>
public sealed class ConferenciaDasCitacoesDoFatoTests
{
    private static readonly DefinicaoDoFato Categorica = Definicao(TipoDoDado.Opcao, FonteValoresFato.Catalogo);

    [Fact(DisplayName = "Alteração que não deixa de valer nenhuma citação não gera recusa")]
    public void Conferir_SemCitacaoQuebrada_NaoRecusa()
    {
        List<FieldError> erros = Conferir(new CatalogoDeFatosBuilder(), "CERTIFICADO", Definicao(TipoDoDado.SimOuNao, ponto: "HABILITACAO"));

        erros.Should().BeEmpty();
    }

    [Fact(DisplayName = "Domínio novo que o modelo de formulário não comporta é recusado, listando o modelo")]
    public void Conferir_QuebraModelo_RecusaListandoOModelo()
    {
        List<FieldError> erros = Conferir(new CatalogoDeFatosBuilder(), "CERTIFICADO", Categorica);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.modelos.HABILITACAO_MEDICINA" && e.Error.Code == FatoCandidatoErrorCodes.AlteracaoQuebraModeloDeFormulario);
    }

    [Fact(DisplayName = "Domínio novo que a regra padrão de outro derivado não comporta é recusado, listando o derivado")]
    public void Conferir_QuebraRegraPadraoDeOutroDerivado_RecusaListandoODerivado()
    {
        List<FieldError> erros = Conferir(new CatalogoDeFatosBuilder(), "RENDA", Categorica);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.regrasPadrao.PERFIL" && e.Error.Code == FatoCandidatoErrorCodes.AlteracaoQuebraRegraPadraoDeOutroFato);
    }

    [Fact(DisplayName = "Fonte nova do fato de membro que o agregado não acompanha é recusada, listando o agregado")]
    public void Conferir_QuebraAgregado_RecusaListandoOAgregado()
    {
        DefinicaoDoFato fonteNova = Definicao(TipoDoDado.Opcao, FonteValoresFato.OpcoesDoProcesso, escopo: EscopoFato.MembroGrupo);

        List<FieldError> erros = Conferir(new CatalogoDeFatosBuilder(), "CATEGORIA_RENDA_MEMBRO_FAMILIA", fonteNova);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.agregados.CATEGORIAS_RENDA" && e.Error.Code == FatoCandidatoErrorCodes.AlteracaoQuebraAgregadoDoFato);
    }

    [Fact(DisplayName = "Domínio novo que a regra de aplicabilidade de uma modalidade não comporta é recusado, listando a modalidade")]
    public void Conferir_QuebraRegraDeAplicabilidade_RecusaListandoAModalidade()
    {
        List<FieldError> erros = Conferir(new CatalogoDeFatosBuilder(), "OPTOU", Categorica);

        erros.Should().ContainSingle().Which.Should().Match<FieldError>(static e =>
            e.Field == "citacoes.modalidades.PSVR_AMPLA" && e.Error.Code == FatoCandidatoErrorCodes.AlteracaoQuebraRegraDeAplicabilidade);
    }

    [Fact(DisplayName = "Fato citado duas vezes pela mesma regra de aplicabilidade gera uma recusa só")]
    public void Conferir_FatoRepetidoQuePassaASerPosterior_RecusaModalidadeUmaVez()
    {
        List<FieldError> erros = Conferir(
            new CatalogoDeFatosBuilder(), "OPTOU", Definicao(TipoDoDado.SimOuNao, ponto: "RESULTADO_FINAL"),
            modalidades: [CitacoesDoFatoBuilder.ModalidadeQueCitaDuasVezes()]);

        FieldError erro = erros.Should().ContainSingle().Which;
        erro.Field.Should().Be("citacoes.modalidades.PSVR_AMPLA");
        erro.Error.Code.Should().Be(FatoCandidatoErrorCodes.AlteracaoQuebraRegraDeAplicabilidade);
        erro.Error.Message.Split("O fato só é conhecido", StringSplitOptions.None).Should().HaveCount(2);
    }

    [Fact(DisplayName = "Modelo de formulário inativo também é conferido")]
    public void Conferir_QuebraModeloInativo_Recusa()
    {
        List<FieldError> erros = Conferir(
            new CatalogoDeFatosBuilder(), "CERTIFICADO", Categorica, modelos: [CitacoesDoFatoBuilder.ModeloInativo()]);

        erros.Should().ContainSingle().Which.Field.Should().Be("citacoes.modelos.HABILITACAO_MEDICINA");
    }

    [Fact(DisplayName = "Agregado que já resolvia antes do membro não trava a alteração que não o causa")]
    public void Conferir_AgregadoJaQuebradoAntes_NaoRecusa()
    {
        CatalogoDeFatosBuilder montagem = new CatalogoDeFatosBuilder()
            .ComMembroDeCategoriaResolvidoEm("HABILITACAO").ComPrecedencia("INSCRICAO", "HABILITACAO");
        DefinicaoDoFato outraFinalidade = Definicao(
            TipoDoDado.Opcao, FonteValoresFato.Catalogo, "HABILITACAO", EscopoFato.MembroGrupo, "Outra finalidade.");

        List<FieldError> erros = Conferir(montagem, "CATEGORIA_RENDA_MEMBRO_FAMILIA", outraFinalidade);

        erros.Should().BeEmpty();
    }

    [Fact(DisplayName = "Modelo que já recusa a precondição por causa de outro fato não esconde a recusa que a alteração causa")]
    public void Conferir_ModeloJaRecusadoPorOutroFato_RecusaACausaDaAlteracao()
    {
        CatalogoDeFatosBuilder montagem = new CatalogoDeFatosBuilder().ComFatoDeOpcao("SEM_VALORES", FonteValoresFato.Catalogo);

        List<FieldError> erros = Conferir(
            montagem, "OPTOU", Categorica,
            modelos: [CitacoesDoFatoBuilder.ModeloComPrecondicaoSobre("OPTOU", "SEM_VALORES")], modalidades: []);

        FieldError citacao = erros.Should().ContainSingle().Which;
        citacao.Field.Should().Be("citacoes.modelos.HABILITACAO_MEDICINA");
        citacao.Error.Message.Should().Contain("O fato 'OPTOU' não pertence ao vocabulário fechado.");
    }

    private static List<FieldError> Conferir(
        CatalogoDeFatosBuilder montagem,
        string codigo,
        DefinicaoDoFato definicao,
        IReadOnlyList<ModeloFormulario>? modelos = null,
        IReadOnlyList<Modalidade>? modalidades = null)
    {
        CatalogoDeFatos antes = montagem.Construir();
        CatalogoDeFatos depois = montagem.Construir();
        Result alteracao = depois.Fatos.Single(f => f.Codigo == codigo).AlterarDefinicao(definicao, depois);
        alteracao.IsSuccess.Should().BeTrue(alteracao.Error?.Message);

        return ConferenciaDasCitacoesDoFato.Conferir(
            codigo, antes, depois, modelos ?? [CitacoesDoFatoBuilder.ModeloComCertificado()], modalidades ?? [CitacoesDoFatoBuilder.ModalidadeQueCitaOptou()]);
    }
}
