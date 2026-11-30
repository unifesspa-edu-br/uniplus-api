namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A recusa do dado que o catálogo deixou de aceitar aponta o campo do documento que o cita, <c>dadoCodigo</c> do item ou do campo
/// do grupo, no mesmo caminho, de posições do documento, que as demais conferências do formulário dão, e sai na ordem do documento: por formulário, os itens
/// e depois os grupos.
/// </summary>
public sealed class CaminhoDasRecusasDeColetabilidadeTests
{
    private const string NaoMaisDeclarado = "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado";

    [Fact(DisplayName = "O item e o campo do grupo recusados apontam o dadoCodigo no formulário, pela posição dele no documento")]
    public void ItemECampoDoGrupo_ApontamODadoCodigoNoFormulario()
    {
        ProcessoSeletivo processo = NovoProcesso();
        Result gravado = processo.DefinirItens(
            [Item("ITEM_A", 0), Item("ITEM_B", 1)], grupos: [Grupo("COMPOSICAO", 2, Item("CAMPO_A", 0), Item("CAMPO_B", 1))], papel: PapelDoFormularioDeTeste.Habilitacao);
        gravado.IsSuccess.Should().BeTrue(string.Join(";", gravado.Errors.Select(static e => e.Error.Message)));

        Result resultado = ConferenciaDeColetabilidadeDeDados.Conferir(processo, CatalogoSemNada());

        resultado.Errors.Select(static e => e.Field).Should().Equal(
            "formularios[0].itens[0].dadoCodigo",
            "formularios[0].itens[1].dadoCodigo",
            "formularios[0].grupos[0].subitens[0].dadoCodigo",
            "formularios[0].grupos[0].subitens[1].dadoCodigo");
        resultado.Errors.Select(static e => e.Error.Code).Should().OnlyContain(codigo => codigo == NaoMaisDeclarado);
    }

    [Fact(DisplayName = "Com mais de um formulário, a ordem do documento é pelo código do formulário, com os itens antes dos grupos de cada um")]
    public void MaisDeUmFormulario_OrdemDoDocumentoEPorFormulario()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Item("HAB_ITEM", 0)], grupos: [Grupo("COMPOSICAO", 1, Item("HAB_CAMPO", 0))], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item("ISEN_ITEM", 0)], papel: PapelDoFormularioDeTeste.IsencaoTaxa).IsSuccess.Should().BeTrue();

        IReadOnlyList<ItemNoDocumento> naoColetaveis = ConferenciaDeColetabilidadeDeDados.NaoColetaveis(processo, CatalogoSemNada());

        naoColetaveis.Select(static n => n.Item.DadoCodigo).Should().Equal("HAB_ITEM", "HAB_CAMPO", "ISEN_ITEM");
        naoColetaveis.Select(static n => n.Caminho).Should().Equal(
            "formularios[0].itens[0]", "formularios[0].grupos[0].subitens[0]", "formularios[1].itens[0]");
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS Caminho da coletabilidade", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static Dictionary<string, DadoCandidatoView> CatalogoSemNada() => new(StringComparer.Ordinal);

    private static DadoColetado Item(string codigo, int ordem) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir();

    private static GrupoColetado Grupo(string codigo, int ordem, params DadoColetado[] campos) =>
        GrupoColetadoDeTeste.Agrupando(codigo, ordem).ComCampos(campos).Construir();
}
