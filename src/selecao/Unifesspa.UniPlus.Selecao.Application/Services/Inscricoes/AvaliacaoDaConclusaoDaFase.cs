namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AvaliacaoDaConclusaoDaFase(IConclusoesDeFase conclusoes, IEnviosDeFormulario envios)
{
    public async Task<ResultadoDaAvaliacaoDaConclusao> AvaliarAsync(
        Guid processoSeletivoId, Guid inscricaoId, ChaveLocal fase, Guid versaoVigente,
        IReadOnlyDictionary<Guid, IReadOnlyList<CodigoDoFormulario>> obrigatoriosPorVersao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(obrigatoriosPorVersao);
        ConclusaoDeFase? conclusao = await conclusoes.ObterAsync(inscricaoId, fase, cancellationToken).ConfigureAwait(false);
        if (conclusao is not null) return new ResultadoDaAvaliacaoDaConclusao.Concluida(conclusao);
        IReadOnlyList<EnvioDeFormulario> enviados = await envios.PorInscricaoAsync(
            processoSeletivoId, inscricaoId, cancellationToken).ConfigureAwait(false);
        return AvaliarEnvios(fase, versaoVigente, obrigatoriosPorVersao, enviados);
    }

    private static ResultadoDaAvaliacaoDaConclusao AvaliarEnvios(ChaveLocal fase, Guid versaoVigente,
        IReadOnlyDictionary<Guid, IReadOnlyList<CodigoDoFormulario>> obrigatoriosPorVersao, IReadOnlyList<EnvioDeFormulario> enviados)
    {
        IReadOnlyList<EnvioDeFormulario> daFase = EnviosDaFase.Da(fase.Valor, enviados);
        ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro? historica = ConclusaoHistorica(obrigatoriosPorVersao, daFase);
        if (historica is not null) return historica;
        IReadOnlyList<CodigoDoFormulario> vigentes = obrigatoriosPorVersao[versaoVigente];
        if (vigentes.Count == 0) return new ResultadoDaAvaliacaoDaConclusao.NaoAplicavel();
        IReadOnlyList<CodigoDoFormulario> faltantes = ConclusaoDaFase.CodigosQueFaltam(vigentes, EnviosDaFase.Codigos(vigentes, daFase));
        return faltantes.Count == 0
            ? new ResultadoDaAvaliacaoDaConclusao.SatisfeitaSoPelaVersaoVigente()
            : new ResultadoDaAvaliacaoDaConclusao.Pendente(faltantes);
    }

    private static ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro? ConclusaoHistorica(
        IReadOnlyDictionary<Guid, IReadOnlyList<CodigoDoFormulario>> obrigatoriosPorVersao, IReadOnlyList<EnvioDeFormulario> enviadosDaFase)
    {
        List<EnvioDeFormulario> anteriores = [];
        foreach (EnvioDeFormulario envio in enviadosDaFase.OrderBy(e => e.EnviadoEm))
        {
            anteriores.Add(envio);
            IReadOnlyList<CodigoDoFormulario> obrigatorios = obrigatoriosPorVersao[envio.VersaoConfiguracaoId];
            if (obrigatorios.Count > 0 && ConclusaoDaFase.Cumprida(obrigatorios, EnviosDaFase.Codigos(obrigatorios, anteriores)))
                return new ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro(envio.VersaoConfiguracaoId, envio.EnviadoEm);
        }
        return null;
    }
}
