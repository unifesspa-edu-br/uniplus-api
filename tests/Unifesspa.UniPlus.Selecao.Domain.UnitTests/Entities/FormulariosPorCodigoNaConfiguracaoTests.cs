namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

/// <summary>
/// O formulário é identificado pelo código: o que ele entrega, a ordem em que o documento o escreve e as seções dos itens
/// dele se conferem por ele, e não por um rótulo à parte (ADR-0171).
/// </summary>
public sealed class FormulariosPorCodigoNaConfiguracaoTests
{
    private static (ProcessoSeletivo Processo, FaseCronograma Fase) ProcessoComFormularioDaInscricao()
    {
        FaseCronograma fase = FaseQueResponde(1, "INSCRICAO", inscricao: true, isencao: true);
        ProcessoSeletivo processo = ProcessoComFases(fase);
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Inscricao);
        return (processo, fase);
    }

    [Fact(DisplayName = "O formulário que ainda entrega exigência de documento não pode ser removido")]
    public void RemoverFormulario_QueEntregaExigencia_Recusa()
    {
        (ProcessoSeletivo processo, FaseCronograma fase) = ProcessoComFormularioDaInscricao();
        processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.IsencaoTaxa, fase.Id), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();
        Result exigido = DefinirRegrasDeDocumento(processo, Exigencia(fase.Id, papel: PapelDoFormularioDeTeste.IsencaoTaxa));
        exigido.IsSuccess.Should().BeTrue(string.Join("; ", exigido.Errors.Select(static e => e.Error.Message)));

        Result resultado = processo.RemoverFormulario(PapelDoFormularioDeTeste.IsencaoTaxa);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(FormulariosDeclaradosErrorCodes.RemocaoDeFormularioComExigencia);
        processo.FormularioDe(PapelDoFormularioDeTeste.IsencaoTaxa).Should().NotBeNull("a recusa não muda o processo");
    }

    [Fact(DisplayName = "O formulário que não entrega exigência é removido")]
    public void RemoverFormulario_SemExigencia_Remove()
    {
        (ProcessoSeletivo processo, FaseCronograma fase) = ProcessoComFormularioDaInscricao();
        processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, fase.Id), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();

        Result resultado = processo.RemoverFormulario(PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao).Should().BeNull();
    }

    [Fact(DisplayName = "Os campos saem na ordem do código do formulário que os coleta e, dentro dele, na ordem do campo")]
    public void Campos_DeDoisFormularios_OrdenaPeloCodigoDoFormularioEDepoisPelaOrdem()
    {
        (ProcessoSeletivo processo, FaseCronograma fase) = ProcessoComFormularioDaInscricao();
        processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, fase.Id), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item("CERTIFICADO", 7), Item("DIPLOMA", 3)], PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        IReadOnlyList<DadoColetado> ordenados = [.. OrdemDaConfiguracao.Campos([.. processo.Campos.Reverse()], processo.Formularios)];

        Guid habilitacao = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.Id;
        ordenados.Take(2).Select(static f => f.DadoCodigo).Should().Equal("DIPLOMA", "CERTIFICADO");
        ordenados.Take(2).Should().OnlyContain(f => f.FormularioId == habilitacao, "HABILITACAO vem antes de INSCRICAO na ordem ordinal");
        ordenados.Skip(2).Select(static f => f.Ordem).Should().BeInAscendingOrder();
    }

    [Fact(DisplayName = "Os campos de um mesmo grupo saem na ordem do campo")]
    public void CamposDoGrupo_OrdenaPelaOrdemDoCampo()
    {
        DadoColetado[] campos = [Item("RENDA", 2), Item("PARENTESCO_MEMBRO_FAMILIA", 0), Item("NOME_DO_MEMBRO", 1)];

        OrdemDaConfiguracao.CamposDoGrupo(campos).Select(static c => c.DadoCodigo).Should().Equal("PARENTESCO_MEMBRO_FAMILIA", "NOME_DO_MEMBRO", "RENDA");
    }

    [Fact(DisplayName = "O item sem seção, no formulário que as exige, é recusado na publicação")]
    public void PendenciaDosItensForaDeSecao_ItemSemSecao_Recusa()
    {
        (ProcessoSeletivo processo, FaseCronograma fase) = ProcessoComFormularioDaInscricao();
        processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, fase.Id), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), [Item("DIPLOMA", 0, pagina: null)], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, null)
            .IsSuccess.Should().BeTrue();

        DomainError? recusa = PendenciasDosFormularios.PendenciaDosItensForaDeSecao(processo.Declaracao());

        recusa.Should().NotBeNull();
        recusa!.Code.Should().Be(FormularioProcessoErrorCodes.ItemForaDeSecao);
    }

    [Fact(DisplayName = "O formulário sem fase declarada é recusado na publicação")]
    public void PendenciaDaFaseDosFormularios_FormularioSemFase_Recusa()
    {
        (ProcessoSeletivo processo, _) = ProcessoComFormularioDaInscricao();
        processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, null), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();

        DomainError? recusa = PendenciasDosFormularios.PendenciaDaFaseDosFormularios(processo.Declaracao());

        recusa.Should().NotBeNull();
        recusa!.Code.Should().Be(FormularioProcessoErrorCodes.SemFase);
    }
}
