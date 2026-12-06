namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using static CasosDeCitacaoDosFormularios;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

public sealed class CitacoesEntreFormulariosTests
{
    [Fact]
    public void DoFormulario_RespostaDeFormularioPosterior_RecusaComoNaoConhecida()
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO", organizadaEmChamadas: false);
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, "RESPOSTA"));
        coleta = coleta with { Formulario = coleta.Formulario with { FaseId = inscricao.Id } };
        ColetaDoFormulario outro = Outro("HABILITACAO", true, "RESPOSTA");
        outro = outro with { Formulario = outro.Formulario with { FaseId = habilitacao.Id } };
        ConhecimentoDosDados conhecimento = Conhecimento(coleta, outro) with { Cronograma = [inscricao, habilitacao] };
        FieldError recusa = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens, Posicoes("CAMPO")).Single();
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("A regra cita dado que não é conhecido no formulário.");
        recusa.Field.Should().Be("itens[0].exibicao[0][0].codigoDoDado");
    }
    [Fact]
    public void DoFormulario_EgressoComOfertaGravada_Aceita()
    {
        ProcessoSeletivo processo = ProcessoOfertando(Ampla(), AcaoAfirmativa("AC_EP", ExigeTodos("EGRESSO_ESCOLA_PUBLICA")));
        ColetaDoFormulario coleta = Coleta(Item("EGRESSO_ESCOLA_PUBLICA", 1), Item("CAMPO", 2, "EGRESSO_ESCOLA_PUBLICA"));
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(processo.Declaracao(), Catalogo()) with { Coletas = [coleta] };
        ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens,
            Posicoes("EGRESSO_ESCOLA_PUBLICA", "CAMPO")).Should().BeEmpty();
    }
}
