namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O julgamento só reúne recursos do mesmo processo, da mesma inscrição e contra a mesma decisão.</summary>
public sealed class RecebimentoDeRecursoTests
{
    private readonly JulgamentoDeRecurso _julgamento = JulgamentoDeTeste.Aberto();

    [Fact]
    public void Receber_GuardaAIdentidadeDaDecisaoRecorrida()
    {
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(_julgamento);

        _julgamento.Receber(recorrida);

        RecursoDoJulgamento recurso = _julgamento.Recursos.Should().ContainSingle().Which;
        (recurso.JulgamentoId, recurso.DecisaoRecorridaId, recurso.ProcessoSeletivoId, recurso.InscricaoId)
            .Should().Be((_julgamento.Id, recorrida.Id, _julgamento.ProcessoSeletivoId, _julgamento.InscricaoId));
    }

    [Fact]
    public void Receber_DecisaoRepetida_NaoDuplica()
    {
        DecisaoContestadaNoRecurso primeira = DecisaoRecorridaDeTeste.Do(_julgamento);
        DecisaoContestadaNoRecurso segunda = DecisaoRecorridaDeTeste.Do(_julgamento);

        _julgamento.Receber(primeira);
        _julgamento.Receber(segunda);
        _julgamento.Receber(primeira);

        _julgamento.Recursos.Select(recurso => recurso.DecisaoRecorridaId).Should().Equal(primeira.Id, segunda.Id);
    }

    [Fact]
    public void Receber_DeOutroProcessoInscricaoOuDecisao_Lanca()
    {
        DecisaoContestada outra = DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), TipoMotivoDeDecisao.Classificacao, null, null);

        DeveRecusar(DecisaoRecorridaDeTeste.De(Guid.CreateVersion7(), _julgamento.InscricaoId, _julgamento.Contestada));
        DeveRecusar(DecisaoRecorridaDeTeste.De(_julgamento.ProcessoSeletivoId, Guid.CreateVersion7(), _julgamento.Contestada));
        DeveRecusar(DecisaoRecorridaDeTeste.De(_julgamento.ProcessoSeletivoId, _julgamento.InscricaoId, outra));
        _julgamento.Recursos.Should().BeEmpty();
    }

    private void DeveRecusar(DecisaoContestadaNoRecurso recorrida) =>
        FluentActions.Invoking(() => _julgamento.Receber(recorrida)).Should().Throw<ArgumentException>();
}
