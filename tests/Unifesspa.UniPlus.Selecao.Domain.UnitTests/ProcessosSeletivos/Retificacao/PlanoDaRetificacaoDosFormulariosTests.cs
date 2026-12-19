namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class PlanoDaRetificacaoDosFormulariosTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_ObrigatoriedadeAlterada_MantemInstanciaEOutrasPropriedades()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FormularioProcesso formulario = FormularioDeTeste.DaInscricao(processo);
        (Guid id, string? titulo, Guid? fase, PaginaDoFormulario[] paginas) = (formulario.Id, formulario.Titulo, formulario.FaseId, formulario.Paginas.ToArray());
        bool obrigatorio = !formulario.Obrigatorio;
        FormulariosDaRetificacao mudanca = new(new HashSet<string>(), new Dictionary<string, bool> { [formulario.Codigo.Valor] = obrigatorio });
        Result resultado = processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], [])) with { Formularios = mudanca });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FormularioProcesso mantido = FormularioDeTeste.DaInscricao(processo);
        mantido.Should().BeSameAs(formulario);
        ConferirPropriedades(mantido, id, titulo, fase, paginas, obrigatorio);
    }

    private static void ConferirPropriedades(FormularioProcesso formulario, Guid id, string? titulo, Guid? fase, PaginaDoFormulario[] paginas, bool obrigatorio)
    {
        formulario.Id.Should().Be(id);
        formulario.Obrigatorio.Should().Be(obrigatorio);
        formulario.Titulo.Should().Be(titulo);
        formulario.FaseId.Should().Be(fase);
        formulario.Paginas.Should().Equal(paginas);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_FormularioRetirado_RemoveSuaColeta()
    {
        ProcessoSeletivo processo = ProcessoPublicadoComColeta();
        FormularioProcesso formulario = FormularioDeTeste.DaInscricao(processo);
        formulario.Paginas.Should().NotBeEmpty();
        processo.Campos.Should().NotBeEmpty();
        processo.GruposColetados.Should().NotBeEmpty();
        processo.TermosExigidos.Should().NotBeEmpty();
        FormulariosDaRetificacao mudanca = new(new HashSet<string> { formulario.Codigo.Valor }, new Dictionary<string, bool>());
        Result resultado = processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], [])) with { Formularios = mudanca });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Declaracao().Coleta.Formularios.Should().NotContain(f => f.Id == formulario.Id);
        processo.Campos.Should().NotContain(c => c.FormularioId == formulario.Id);
        processo.GruposColetados.Should().NotContain(g => g.FormularioId == formulario.Id);
        processo.TermosExigidos.Should().NotContain(t => t.FormularioId == formulario.Id);
    }
    [Fact]
    public void AplicarDocumentoDaRetificacao_AlteraUmFormulario_PreservaOutro()
    {
        ProcessoSeletivo processo = ProcessoPublicadoComDoisFormularios();
        FormularioProcesso alterado = processo.Declaracao().Coleta.Formularios.Single(f => f.Codigo.Valor == "NOVO");
        FormularioProcesso outro = processo.Declaracao().Coleta.Formularios.Single(f => f.Codigo.Valor != "NOVO" && f.Codigo.Valor != "RECURSO_RESULTADO");
        bool anterior = outro.Obrigatorio;
        FormulariosDaRetificacao mudanca = new(new HashSet<string>(), new Dictionary<string, bool> { [alterado.Codigo.Valor] = !alterado.Obrigatorio });
        Result resultado = processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], [])) with { Formularios = mudanca });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Declaracao().Coleta.Formularios.Single(f => f.Id == outro.Id).Should().BeSameAs(outro);
        outro.Obrigatorio.Should().Be(anterior);
    }

    private static ProcessoSeletivo ProcessoPublicadoComDoisFormularios()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar("NOVO").Value!, processo.CronogramaFases.Single().Id, false);
        processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        Result<VersaoConfiguracao> publicacao = PublicarComDadosPadrao(processo, Relogio());
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        return processo;
    }

    private static ProcessoSeletivo ProcessoPublicadoComColeta()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DadoColetado campo = DadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA", 0).Construir();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 1).ComCampos(campo).Construir();
        processo.DefinirItens([], grupos: [grupo]).IsSuccess.Should().BeTrue();
        processo.DefinirTermos([ApoioFormulariosDoProcesso.Termo("VERACIDADE")], PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();
        Result<VersaoConfiguracao> publicacao = PublicarComDadosPadrao(processo, Relogio());
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        return processo;
    }

}
