namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvaliacaoDaConclusaoDaFase(IConclusoesDeFase conclusoes, IEnviosDeFormulario envios)
{
    public async Task<ResultadoDaAvaliacaoDaConclusao> AvaliarAsync(
        Guid processoSeletivoId, Guid inscricaoId, ChaveLocal fase,
        IReadOnlyList<CodigoDoFormulario> obrigatoriosQueSeAplicam, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(obrigatoriosQueSeAplicam);
        ConclusaoDeFase? conclusao = await conclusoes.ObterAsync(inscricaoId, fase, cancellationToken).ConfigureAwait(false);
        if (conclusao is not null)
            return new ResultadoDaAvaliacaoDaConclusao.Concluida(conclusao);
        if (obrigatoriosQueSeAplicam.Count == 0)
            return new ResultadoDaAvaliacaoDaConclusao.NaoAplicavel();
        IReadOnlyList<EnvioDeFormulario> enviados = await envios.PorInscricaoAsync(
            processoSeletivoId, inscricaoId, cancellationToken).ConfigureAwait(false);
        return AvaliarEnvios(fase, obrigatoriosQueSeAplicam, enviados);
    }

    private static ResultadoDaAvaliacaoDaConclusao AvaliarEnvios(ChaveLocal fase,
        IReadOnlyList<CodigoDoFormulario> obrigatoriosQueSeAplicam, IReadOnlyList<EnvioDeFormulario> enviados)
    {
        HashSet<string> codigosEnviados = enviados.Where(e => e.FaseChave == fase.Valor)
            .Select(e => e.FormularioCodigo).ToHashSet(StringComparer.Ordinal);
        HashSet<CodigoDoFormulario> enviadosDaFase = obrigatoriosQueSeAplicam
            .Where(c => codigosEnviados.Contains(c.Valor)).ToHashSet();
        IReadOnlyList<CodigoDoFormulario> faltantes = ConclusaoDaFase.CodigosQueFaltam(obrigatoriosQueSeAplicam, enviadosDaFase);
        return faltantes.Count == 0 ? new ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro() : new ResultadoDaAvaliacaoDaConclusao.Pendente(faltantes);
    }
}
