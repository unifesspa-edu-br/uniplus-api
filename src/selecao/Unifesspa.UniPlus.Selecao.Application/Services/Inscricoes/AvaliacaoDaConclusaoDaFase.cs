namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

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
        ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro? historica = ConclusaoHistorica(fase, obrigatoriosPorVersao, enviados);
        if (historica is not null) return historica;
        IReadOnlyList<CodigoDoFormulario> vigentes = obrigatoriosPorVersao[versaoVigente];
        if (vigentes.Count == 0) return new ResultadoDaAvaliacaoDaConclusao.NaoAplicavel();
        IReadOnlyList<CodigoDoFormulario> faltantes = ConclusaoDaFase.CodigosQueFaltam(vigentes, EnviosDaFase.Codigos(fase.Valor, vigentes, enviados));
        return faltantes.Count == 0 ? CumpridaNaVersaoVigente(fase, versaoVigente, vigentes, enviados) : new ResultadoDaAvaliacaoDaConclusao.Pendente(faltantes);
    }

    private static ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro CumpridaNaVersaoVigente(ChaveLocal fase, Guid versaoVigente,
        IReadOnlyList<CodigoDoFormulario> vigentes, IReadOnlyList<EnvioDeFormulario> enviados)
    {
        HashSet<string> codigos = vigentes.Select(c => c.Valor).ToHashSet(StringComparer.Ordinal);
        DateTimeOffset ultimo = enviados.Where(e => e.FaseChave == fase.Valor && codigos.Contains(e.FormularioCodigo)).Max(e => e.EnviadoEm);
        return new ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro(versaoVigente, ultimo);
    }

    private static ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro? ConclusaoHistorica(ChaveLocal fase,
        IReadOnlyDictionary<Guid, IReadOnlyList<CodigoDoFormulario>> obrigatoriosPorVersao, IReadOnlyList<EnvioDeFormulario> enviados)
    {
        List<EnvioDeFormulario> anteriores = [];
        foreach (EnvioDeFormulario envio in enviados.Where(e => e.FaseChave == fase.Valor).OrderBy(e => e.EnviadoEm))
        {
            anteriores.Add(envio);
            IReadOnlyList<CodigoDoFormulario> obrigatorios = obrigatoriosPorVersao[envio.VersaoConfiguracaoId];
            if (obrigatorios.Count > 0 && ConclusaoDaFase.Cumprida(obrigatorios, EnviosDaFase.Codigos(fase.Valor, obrigatorios, anteriores)))
                return new ResultadoDaAvaliacaoDaConclusao.CumpridaSemRegistro(envio.VersaoConfiguracaoId, envio.EnviadoEm);
        }
        return null;
    }
}
