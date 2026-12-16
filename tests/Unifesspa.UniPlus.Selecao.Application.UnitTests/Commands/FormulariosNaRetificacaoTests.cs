namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using FormularioNoDocumento = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento.FormularioNoDocumento;

public sealed class FormulariosNaRetificacaoTests
{
    private static readonly DateTimeOffset Instante = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);
    private const string Campo = "/formularios/0/permiteEnviarComOCadastroEmAnalise";
    private static readonly AlteracoesDoDocumento Alteracoes = new([
        new("/formularios", "INSCRICAO", "permiteEnviarComOCadastroEmAnalise", Campo, TipoDaAlteracao.CampoAlterado),
        new("/formularios", "INSCRICAO", "titulo", "/formularios/0/titulo", TipoDaAlteracao.CampoAlterado)]);

    [Fact]
    public void Conferir_FormularioDeFaseEmCurso_AceitaOpcao() =>
        Conferir(Instante.AddDays(1)).Should().BeEmpty();

    [Fact]
    public void Conferir_FormularioDeFaseConcluida_AcumulaRecusaIndependente()
    {
        IReadOnlyList<FieldError> recusas = [.. AlteracoesAceitasNaRetificacao.Conferir(Alteracoes), .. Conferir(Instante.AddDays(-1))];
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("/formularios/0/titulo", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
            (Campo, RetificacaoErrorCodes.FaseConcluidaAlterada));
    }

    private static IReadOnlyList<FieldError> Conferir(DateTimeOffset fim)
    {
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("inscricao").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.Parse("11111111-1111-7111-8111-111111111111"), "INSCRICAO", OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: Instante.AddDays(-5), Fim: fim, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;
        FasesIniciadas iniciadas = new([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]);
        DadosDaExecucao dados = new() { Instante = Instante, FasesIniciadas = iniciadas, ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() };
        return ConferenciaDosFormulariosDeFaseConcluida.Conferir(Alteracoes,
            [new FormularioNoDocumento(0, "INSCRICAO", "inscricao")], new AndamentoDasFases([fase], [], dados));
    }
}
