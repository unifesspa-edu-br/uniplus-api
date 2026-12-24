namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Apura as análises sem banca pelas modalidades das pessoas convocadas, sem ler inscrição nem resposta de ninguém.</summary>
internal sealed partial class AnalisesSemBancaDosConvocados(ConfiguracaoVigenteDoProcesso configuracoes,
    BancasProntasParaReceberConvocados prontas, ILogger<AnalisesSemBancaDosConvocados> logger) : IAnalisesSemBancaDosConvocados
{
    public async Task<AnalisesSemBanca?> ApurarAsync(Guid processoSeletivoId, Guid faseId, Guid versaoConfiguracaoId,
        IReadOnlyCollection<string> modalidades, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(modalidades);
        Result<ConfiguracaoVigente> versao = await configuracoes
            .LerDaVersaoAsync(processoSeletivoId, versaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (versao.Value?.Configuracao is not { } configuracao
            || configuracao.Cronograma.CronogramaFases.FirstOrDefault(item => item.Id == faseId) is not { } fase)
        {
            LogNaoApurada(logger, processoSeletivoId, faseId);
            return null;
        }

        return await ApurarNosLugaresAsync(processoSeletivoId, LugarQueRecebeConvocados.Da(fase, configuracao),
            modalidades, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AnalisesSemBanca> ApurarNosLugaresAsync(Guid processoSeletivoId, IReadOnlyList<LugarQueRecebeConvocados> lugares,
        IReadOnlyCollection<string> modalidades, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        List<AnaliseSemBanca> semPrevista = [];
        List<AnaliseSemBanca> semPronta = [];
        foreach (LugarQueRecebeConvocados lugar in lugares)
        {
            AnalisesDaModalidade[] analises = [.. modalidades.Where(modalidade => PodeReceber(lugar, modalidade)).Select(lugar.DaModalidade)];
            semPrevista.AddRange(NaOrdem(lugar, [.. analises.SelectMany(static daModalidade => daModalidade.SemBanca)]));
            foreach (AnaliseComBancas analise in ComBancaNaOrdem(lugar, analises))
            {
                if (!await TemBancaProntaAsync(processoSeletivoId, lugar, analise, instante, cancellationToken).ConfigureAwait(false))
                    semPronta.Add(new(lugar.EtapaId, analise.Tipo.Nome));
            }
        }

        return new([.. semPrevista.Distinct()], [.. semPronta.Distinct()]);
    }

    private async Task<bool> TemBancaProntaAsync(Guid processoSeletivoId, LugarQueRecebeConvocados lugar, AnaliseComBancas analise,
        DateTimeOffset instante, CancellationToken cancellationToken) =>
        (await prontas.DentreAsync(processoSeletivoId, lugar.FaseId, lugar.EtapaId, analise.Bancas, instante, cancellationToken)
            .ConfigureAwait(false)).Count > 0;

    // O público que só depende da modalidade já exclui quem não passa pela etapa; o que cita uma resposta fica indeterminado.
    private static bool PodeReceber(LugarQueRecebeConvocados lugar, string modalidade) =>
        lugar.Recebe(ModalidadeDoCandidato.SoAModalidade(modalidade)) != Ternario.Falso;

    private static IEnumerable<AnaliseComBancas> ComBancaNaOrdem(LugarQueRecebeConvocados lugar, AnalisesDaModalidade[] analises)
    {
        HashSet<Guid> comBanca = [.. analises.SelectMany(static daModalidade => daModalidade.ComBanca).Select(static analise => analise.PrimeiraBancaId)];
        return lugar.Analises.Where(analise => comBanca.Contains(analise.PrimeiraBancaId));
    }

    private static IEnumerable<AnaliseSemBanca> NaOrdem(LugarQueRecebeConvocados lugar, HashSet<TipoDeBancaCopiado> semBanca) =>
        lugar.Analises.Select(static analise => analise.Tipo).Where(semBanca.Contains).Select(tipo => new AnaliseSemBanca(lugar.EtapaId, tipo.Nome));

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "As análises sem banca da fase {FaseId} do processo {ProcessoSeletivoId} não foram apuradas: a versão da configuração ou a fase não pôde ser lida.")]
    private static partial void LogNaoApurada(ILogger logger, Guid processoSeletivoId, Guid faseId);
}
