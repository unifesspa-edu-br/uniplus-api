namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PublicacaoDeFormulariosComPendenciasTests
{
    [Fact]
    public void Paginas_DoisFormularios_DevolveTodasNaOrdemDoCodigo()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Guid fase = processo.CronogramaFases[0].Id;
        ConfiguracaoDeclarada configuracao = ComFormularios(processo, Formulario(PapelDoFormularioDeTeste.IsencaoTaxa, fase), FormularioComBlocoInvalido(PapelDoFormularioDeTeste.Habilitacao, fase));
        CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Para(processo)).Select(static e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            ("formularios", EstruturaFormularioErrorCodes.SecaoComBloco, "Uma seção não declara bloco de sistema."), FaltaDaRevisao(), FaltaDaRevisao());
    }

    [Fact]
    public void Paginas_FormularioSemFaseEOutroComEstruturaInvalida_DevolveRecusasIndependentes()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Guid fase = processo.CronogramaFases[0].Id;
        ConfiguracaoDeclarada configuracao = ComFormularios(processo, Formulario(PapelDoFormularioDeTeste.IsencaoTaxa, fase), Formulario(PapelDoFormularioDeTeste.Habilitacao, null));
        CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Para(processo)).Select(static e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            ("formularios", FormularioProcessoErrorCodes.SemFase, "O formulário ainda não declara a fase em que é respondido."), FaltaDaRevisao());
    }

    [Fact]
    public void Teto_DoisFormularios_DevolveUmaRecusaParaCada()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Guid fase = processo.CronogramaFases[0].Id;
        FormularioProcesso primeiro = FormularioValido(PapelDoFormularioDeTeste.Habilitacao, fase);
        FormularioProcesso segundo = FormularioValido(PapelDoFormularioDeTeste.IsencaoTaxa, fase);
        ConfiguracaoDeclarada configuracao = ComItens(processo, primeiro, segundo);
        CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Para(processo)).Select(static e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            ("formularios", ItemFormularioErrorCodes.ItensEmExcesso, "O formulário admite no máximo 200 itens; vieram 201."),
            ("formularios", ItemFormularioErrorCodes.ItensEmExcesso, "O formulário admite no máximo 200 itens; vieram 202."));
    }

    private static (string, string, string) FaltaDaRevisao() =>
        ("formularios", EstruturaFormularioErrorCodes.BlocoExigidoAusente, "O formulário precisa do bloco REVISAO_E_ACEITE.");

    private static FormularioProcesso FormularioComBlocoInvalido(PapelDoFormularioDeTeste papel, Guid fase) =>
        FormularioProcesso.Proposto(FormularioDeTeste.DeclaradoNoPapel(papel, fase),
            [PaginaDoFormulario.Criar(new("DADOS", 0, TipoPaginaFormulario.Secao, BlocoSistema.ComprovacaoDocumental), "Dados", null, null).Value!]);

    private static FormularioProcesso FormularioValido(PapelDoFormularioDeTeste papel, Guid fase) =>
        FormularioProcesso.Proposto(FormularioDeTeste.DeclaradoNoPapel(papel, fase), FormularioDeTeste.Paginas(papel));

    private static FormularioProcesso Formulario(PapelDoFormularioDeTeste papel, Guid? fase) =>
        FormularioProcesso.Proposto(FormularioDeTeste.DeclaradoNoPapel(papel, fase), []);

    private static ConfiguracaoDeclarada ComFormularios(ProcessoSeletivo processo, params FormularioProcesso[] formularios)
    {
        ConfiguracaoDeclarada raiz = processo.Declaracao();
        ColetaDeclarada c = raiz.Coleta;
        return raiz.ComColeta(new(c.Campos, c.GruposColetados, [.. c.Formularios, .. formularios], c.TermosExigidos, c.OpcoesDeclaradas, c.RegrasDerivacao, c.ReferenciaTemporalDados));
    }

    private static ConfiguracaoDeclarada ComItens(ProcessoSeletivo processo, FormularioProcesso primeiro, FormularioProcesso segundo)
    {
        ConfiguracaoDeclarada raiz = ComFormularios(processo, segundo, primeiro);
        DadoColetado[] itens = [.. Itens(primeiro, 201), .. Itens(segundo, 202)];
        ColetaDeclarada c = raiz.Coleta;
        return raiz.ComColeta(new([.. c.Campos, .. itens], c.GruposColetados, c.Formularios, c.TermosExigidos, c.OpcoesDeclaradas, c.RegrasDerivacao, c.ReferenciaTemporalDados));
    }

    private static IEnumerable<DadoColetado> Itens(FormularioProcesso formulario, int quantidade)
    {
        foreach (int i in Enumerable.Range(0, quantidade))
        {
            DadoColetado item = DadoColetadoDeTeste.Coletando($"DADO_{i}", i).NaSecao(FormularioDeTeste.Secao).Construir();
            item.VincularFormulario(formulario);
            yield return item;
        }
    }
}
