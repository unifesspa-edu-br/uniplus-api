namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As notas do ENEM vigentes e o que o retorno do INEP diz de cada inscrição, lidos juntos, sob a trava do processo ou no mesmo instante do banco.</summary>
/// <param name="CursosSemLinhaConcorrente">Os cursos em que todas as linhas do arquivo do INEP são eliminadas: não têm avaliação.</param>
/// <param name="CursosAguardandoDecisao">Os cursos em que a banca ainda precisa decidir o conflito.</param>
internal sealed record NotasDoEnemLidas(
    IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<EvidenciasDaInscricaoDoInep> Evidencias, IReadOnlyList<PendenciaNoCurso> CursosSemLinhaConcorrente,
    IReadOnlyList<PendenciaNoCurso> CursosAguardandoDecisao)
{
    /// <summary>Só a quantidade: as notas não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"{nameof(NotasDoEnemLidas)}: {Avaliacoes.Count} avaliações";
}
