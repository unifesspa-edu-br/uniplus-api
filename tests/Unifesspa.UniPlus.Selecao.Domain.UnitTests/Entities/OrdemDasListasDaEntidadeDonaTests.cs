namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

/// <summary>
/// A entidade dona de uma lista com ordem de negócio a devolve ordenada, qualquer que seja a ordem em que os filhos foram
/// entregues ou vieram do banco; a declaração da configuração lê as listas já ordenadas.
/// </summary>
public sealed class OrdemDasListasDaEntidadeDonaTests
{
    private static readonly string HashFixo = string.Concat(Enumerable.Repeat("ab01234567", 7))[..64];

    [Fact(DisplayName = "Os itens de um grupo de comprovação saem na ordem declarada, e a lista plana do processo traz cada regra seguida dos seus itens")]
    public void RegraDeComprovacao_ItensForaDeOrdem_SaemNaOrdemDeclarada()
    {
        Guid fase = Guid.CreateVersion7();
        RegraDeComprovacao terceiro = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoGeral(fase, obrigatorio: false, consequencia: null), 3).Value!;
        RegraDeComprovacao primeiro = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoGeral(fase, obrigatorio: false, consequencia: null), 1).Value!;
        RegraDeComprovacao segundo = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoGeral(fase, obrigatorio: false, consequencia: null), 2).Value!;

        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.TodosOsItens, null, null), 1, [], [terceiro, primeiro, segundo]).Value!;

        grupo.Itens.Select(static item => item.Ordem).Should().Equal(1, 2, 3);
        grupo.EnumerarRegraEItens().Select(static regra => regra.Ordem).Should().Equal(1, 1, 2, 3);
    }

    [Fact(DisplayName = "As páginas de um formulário saem na ordem declarada, e a estrutura as acompanha")]
    public void FormularioProcesso_PaginasForaDeOrdem_SaemNaOrdemDeclarada()
    {
        IReadOnlyList<PaginaDoFormulario> naOrdem = FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao);

        FormularioProcesso formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao, [.. naOrdem.Reverse()]);

        formulario.Paginas.Select(static pagina => pagina.Ordem).Should().BeInAscendingOrder();
        formulario.Estrutura.Select(static pagina => pagina.Codigo).Should().Equal(naOrdem.Select(static pagina => pagina.Codigo));
    }

    [Fact(DisplayName = "Os campos de um grupo repetível saem na ordem declarada")]
    public void GrupoColetado_SubitensForaDeOrdem_SaemNaOrdemDeclarada()
    {
        FormularioProcesso formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        DadoColetado[] campos =
        [
            DadoColetadoDeTeste.Coletando("RENDA", 2).NoFormulario(formulario).Construir(),
            DadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA", 0).NoFormulario(formulario).Construir(),
            DadoColetadoDeTeste.Coletando("NOME_DO_MEMBRO", 1).NoFormulario(formulario).Construir(),
        ];

        GrupoColetado grupo = GrupoColetado.Criar(
            "COMPOSICAO_FAMILIAR", 0, FormularioDeTeste.Secao, "Composição familiar", new OcorrenciasDoGrupo(0, 5, IncluiCandidato: false),
            new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Nunca), campos).Value!;

        grupo.Subitens.Select(static campo => campo.DadoCodigo).Should().Equal("PARENTESCO_MEMBRO_FAMILIA", "NOME_DO_MEMBRO", "RENDA");
        grupo.ParaGrafo().Subitens.Select(static campo => campo.DadoCodigo).Should().Equal("PARENTESCO_MEMBRO_FAMILIA", "NOME_DO_MEMBRO", "RENDA");
    }

    [Fact(DisplayName = "As regras de cálculo de um dado saem na ordem declarada")]
    public void ConfiguracaoDerivacaoDado_RegrasForaDeOrdem_SaemNaOrdemDeclarada()
    {
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar(
            "MODALIDADE", [RegraDoCalculo(2, "LB_Q"), RegraDoCalculo(0, "AC"), RegraDoCalculo(1, "LB_PPI")]).Value!;

        calculo.Regras.Select(static regra => regra.Ordem).Should().Equal(0, 1, 2);
    }

    [Fact(DisplayName = "Os destinos da cascata saem pela modalidade de origem e, dentro dela, na ordem declarada")]
    public void ConfiguracaoCascataRemanejamento_DestinosForaDeOrdem_SaemNaOrdemDeclarada()
    {
        DestinoRemanejamento[] destinos =
        [
            Destino("LB_Q", 2, "LB_PPI"),
            Destino("LB_PPI", 2, "LB_PCD"),
            Destino("LB_Q", 1, "LB_PCD"),
            Destino("LB_PPI", 1, "LB_Q"),
        ];

        ConfiguracaoCascataRemanejamento cascata = ConfiguracaoCascataRemanejamento.Criar(
            ReferenciaRegra.De(CriterioDeRemanejamento.OrdemDaLei12711.Codigo(), "v1", HashFixo), "AC", destinos).Value!;

        cascata.Destinos.Select(static destino => (destino.ModalidadeOrigemCodigo, destino.Ordem))
            .Should().Equal(("LB_PPI", 1), ("LB_PPI", 2), ("LB_Q", 1), ("LB_Q", 2));
    }

    [Fact(DisplayName = "Os formulários do processo saem pela ordem do código, e a declaração da configuração os traz na mesma ordem")]
    public void ProcessoSeletivo_FormulariosForaDeOrdem_SaemPelaOrdemDoCodigo()
    {
        ProcessoSeletivo processo = ComHabilitacao();

        processo.Formularios.Select(static formulario => formulario.Codigo.Valor).Should().BeInAscendingOrder(StringComparer.Ordinal).And.HaveCountGreaterThan(1);
        processo.Declaracao().Coleta.Formularios.Select(static formulario => formulario.Id)
            .Should().Equal(processo.Formularios.Select(static formulario => formulario.Id));
    }

    [Fact(DisplayName = "Os critérios de desempate saem na ordem declarada, e a declaração os traz na mesma ordem")]
    public void ProcessoSeletivo_CriteriosForaDeOrdem_SaemNaOrdemDeclarada()
    {
        ProcessoSeletivo processo = ApoioDoDesempatePorAreaEnem.NovoProcesso();
        processo.DefinirCriteriosDesempate([ApoioDoDesempatePorAreaEnem.MaiorIdade(2), ApoioDoDesempatePorAreaEnem.PorArea(1, "LINGUAGENS")]).IsSuccess.Should().BeTrue();

        processo.CriteriosDesempate.Select(static criterio => criterio.Ordem).Should().Equal(1, 2);
        processo.Declaracao().Avaliacao.CriteriosDesempate.Select(static criterio => criterio.Ordem).Should().Equal(1, 2);
    }

    private static RegraDerivacaoConfigurada RegraDoCalculo(int ordem, string contribui) =>
        RegraDerivacaoConfigurada.Criar(ordem, contribui, [CondicaoRegraDerivacao.Criar(0, "COR_RACA", Operador.Igual, System.Text.Json.JsonSerializer.SerializeToElement("INDIGENA")).Value!]).Value!;

    private static DestinoRemanejamento Destino(string origem, int ordem, string destino) =>
        DestinoRemanejamento.Criar(origem, ordem, destino).Value!;
}
