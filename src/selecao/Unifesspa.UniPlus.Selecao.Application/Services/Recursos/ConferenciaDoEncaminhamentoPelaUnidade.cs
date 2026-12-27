namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz a banca que recebe o recurso ou por que a unidade não pode encaminhá-lo ou indicá-la agora. Só decide: não lê nem grava, e
/// nenhuma recusa diz quem avaliou a pessoa nem por que a banca ficou de fora.
/// </summary>
internal static class ConferenciaDoEncaminhamentoPelaUnidade
{
    internal static Result<DestinoDoRecurso> Encaminhar(RecursoDeChamadaParaAUnidade recurso) => recurso.Decisao.Situacao switch
    {
        SituacaoDoEncaminhamentoDaChamada.Escolhida => Result<DestinoDoRecurso>.Success(new(recurso.Decisao.Banca!.Value, recurso.Decisao.Versao!.Value)),
        SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca => Result<DestinoDoRecurso>.Failure(JulgamentoDeRecursoErrors.AnaliseManual()),
        SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido => Result<DestinoDoRecurso>.Failure(JulgamentoDeRecursoErrors.DestinoNaoDefinido()),
        SituacaoDoEncaminhamentoDaChamada.BancasMudaram => Result<DestinoDoRecurso>.Failure(GravacaoDoJulgamento.Conflito()),
        _ => Result<DestinoDoRecurso>.Failure(JulgamentoDeRecursoErrors.SemBancaApta()),
    };

    internal static Result<DestinoDoRecurso> EncaminharForaDeChamada(
        IReadOnlyList<Guid> possiveis, IReadOnlySet<Guid> encerradas, Guid versaoRegente)
    {
        if (possiveis.Count > 1) { return Result<DestinoDoRecurso>.Failure(JulgamentoDeRecursoErrors.DestinoNaoDefinido()); }
        return possiveis.Count == 1 && !encerradas.Contains(possiveis[0])
            ? Result<DestinoDoRecurso>.Success(new(possiveis[0], versaoRegente))
            : Result<DestinoDoRecurso>.Failure(JulgamentoDeRecursoErrors.SemBancaApta());
    }

    internal static Result<DestinoDoRecurso> Indicar(RecursoDeChamadaParaAUnidade recurso, Guid bancaId, IReadOnlySet<Guid> encerradas)
    {
        if (recurso.Decisao.Situacao == SituacaoDoEncaminhamentoDaChamada.Escolhida)
            return Result<DestinoDoRecurso>.Failure(JulgamentoDeRecursoErrors.AnaliseAutomatica());
        if (recurso.Decisao.Situacao == SituacaoDoEncaminhamentoDaChamada.BancasMudaram)
            return Result<DestinoDoRecurso>.Failure(GravacaoDoJulgamento.Conflito());
        List<FieldError> erros = [];
        // Só da banca deste recurso se diz que está encerrada: de outra, a unidade pode nem cuidar.
        bool daAnalise = recurso.Bancas?.Declaradas.Contains(bancaId) == true;
        if (daAnalise && encerradas.Contains(bancaId)) { erros.Add(new("bancaId", JulgamentoDeRecursoErrors.BancaEncerrada())); }
        if (!Apta(recurso, bancaId)) { erros.Add(new("bancaId", JulgamentoDeRecursoErrors.BancaNaoApta())); }
        return erros.Count > 0 ? Result<DestinoDoRecurso>.ValidationFailure(erros)
            : Result<DestinoDoRecurso>.Success(new(bancaId, recurso.Bancas!.VersaoConfiguracaoId));
    }

    internal static Result<DestinoDoRecurso> IndicarForaDeChamada(
        IReadOnlyList<Guid> possiveis, Guid bancaId, IReadOnlySet<Guid> encerradas)
    {
        if (possiveis.Count == 1 && !encerradas.Contains(possiveis[0]))
            return Result<DestinoDoRecurso>.Failure(JulgamentoDeRecursoErrors.AnaliseAutomatica());
        List<FieldError> erros = [];
        if (possiveis.Contains(bancaId) && encerradas.Contains(bancaId)) { erros.Add(new("bancaId", JulgamentoDeRecursoErrors.BancaEncerrada())); }
        // Fora da chamada não há dados para demonstrar a aptidão da banca indicada.
        erros.Add(new("bancaId", JulgamentoDeRecursoErrors.BancaNaoApta()));
        return Result<DestinoDoRecurso>.ValidationFailure(erros);
    }

    private static bool Apta(RecursoDeChamadaParaAUnidade recurso, Guid bancaId)
    {
        if (recurso.Bancas is not { } bancas || recurso.Aptidao is not { } aptidao) { return false; }
        Guid[] ids = [.. bancas.QueAtendem.Select(static banca => banca.Id)];
        BancaParaRecurso? banca = aptidao.Bancas.FirstOrDefault(item => item.Id == bancaId);
        return ids.Contains(bancaId) && banca is { ComposicaoPronta: true, Impedida: false }
            && BancasQueAUnidadePodeIndicar.PeloEdital(ids, bancas.Dedicadas, bancas.Declaracao,
                aptidao.Parecer ?? ParecerDaDecisaoContestada.Desconhecido).Contains(bancaId);
    }
}
