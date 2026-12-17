namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class CausasQueImpedemCongelarConfirmacaoDoInepTests
{
    private const string Codigo = HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem;
    private const string Item = "cronograma_homologacao_das_inscricoes_com_confirmacao_do_inep";

    [Fact]
    public void ComConfirmacaoESemNotaDoEnem_CompletudeTrazCausaEPainelFicaPendente()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: ApoioConformidadePublicabilidadeEstrutural.FaseBaseDaImportacao(comConfirmacaoDoInep: true));
        FieldError causa = Causas(processo).Single(c => c.Error.Code == Codigo);

        causa.Field.Should().Be("fases[0].regraDeHomologacao.alternativas[0].condicoes[0].tipo");
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Single(i => i.Codigo == Item).Ok.Should().BeFalse();
    }

    [Fact]
    public void ComConfirmacaoENotaDoEnem_CompletudeNaoTrazCausa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: ApoioConformidadePublicabilidadeEstrutural.FaseBaseDaImportacao(comConfirmacaoDoInep: true));
        processo.DefinirClassificacao(ApoioDoDesempatePorAreaEnem.ClassificacaoEnem()).IsSuccess.Should().BeTrue();
        ApoioDoDesempatePorAreaEnem.DeclararEtapaDeNotaDoEnem(processo);

        Causas(processo).Should().NotContain(c => c.Error.Code == Codigo);
    }

    private static IReadOnlyList<FieldError> Causas(ProcessoSeletivo processo)
    {
        ContextoDaConferencia contexto = ContextoDaConferencia.De(processo.Declaracao(), CadastrosDeTeste.Para(processo));
        return [.. CausasQueImpedemCongelar.Assuntos.Single(a => a.Nome == NomeDoAssunto.Completude).Causas(contexto)];
    }
}
