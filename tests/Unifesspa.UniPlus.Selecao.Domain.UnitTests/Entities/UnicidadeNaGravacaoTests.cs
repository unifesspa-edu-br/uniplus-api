namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class UnicidadeNaGravacaoTests
{
    [Fact]
    public void DefinirDadosColetados_DoisCodigosDeOutroFormulario_RecusaCadaCodigoNaOrdem()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([], papel: PapelDoFormularioDeTeste.Habilitacao,
            grupos: [Grupo("GRUPO_A", 0, "CAMPO_A"), Grupo("GRUPO_B", 1, "CAMPO_B")]).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirItens([Item("GRUPO_B", 2)], papel: PapelDoFormularioDeTeste.IsencaoTaxa,
            grupos: [Grupo("GRUPO_A", 0, "OUTRO")]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            (null, DadoColetadoErrorCodes.DadoDuplicado, "O código 'GRUPO_A' já é usado por um dado ou grupo de outro formulário do processo."),
            (null, DadoColetadoErrorCodes.DadoDuplicado, "O código 'GRUPO_B' já é usado por um dado ou grupo de outro formulário do processo."));
    }

    [Fact]
    public void DefinirDadosColetados_DoisDadosComOutroProdutor_RecusaCadaCodigoNaOrdemDaConfiguracao()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Item("DADO_A", 0), Item("DADO_B", 1)], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirItens([Item("DADO_B", 0), Item("DADO_A", 1)], papel: PapelDoFormularioDeTeste.IsencaoTaxa);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            (null, DadoColetadoErrorCodes.DadoDuplicado, "O dado 'DADO_A' já é coletado pelo formulário de HABILITACAO."),
            (null, DadoColetadoErrorCodes.DadoDuplicado, "O dado 'DADO_B' já é coletado pelo formulário de HABILITACAO."));
    }

    [Fact]
    public void DefinirDadosColetados_CodigoRepetidoNoPedido_RecusaOutroFormularioUmaVez()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([], papel: PapelDoFormularioDeTeste.Habilitacao, grupos: [Grupo("GRUPO_A", 0, "CAMPO")]).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirItens([Item("GRUPO_A", 0), Item("GRUPO_A", 1)], papel: PapelDoFormularioDeTeste.IsencaoTaxa);

        resultado.Errors.Where(static e => e.Error.Message == "O código 'GRUPO_A' já é usado por um dado ou grupo de outro formulário do processo.")
            .Should().ContainSingle().Which.Field.Should().BeNull();
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS Grupos", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static DadoColetado Item(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem).Construir();

    private static GrupoColetado Grupo(string codigo, int ordem, string campo) =>
        GrupoColetadoDeTeste.Agrupando(codigo, ordem).NaSecao(FormularioDeTeste.Secao).ComCampos(Item(campo, 0)).Construir();
}
