namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>Impede a retirada de bancas com designação ou ato praticado.</summary>
public static class ConferenciaDosVinculosDasBancasRetiradas
{
    public static IReadOnlyList<FieldError> Conferir(IEnumerable<BancaRetirada> retiradas, DadosDaExecucao dados, CronogramaDoProcesso? cronograma = null, EtapasDoProcesso? etapas = null)
    {
        ArgumentNullException.ThrowIfNull(retiradas);
        ArgumentNullException.ThrowIfNull(dados);
        BancaRetirada[] bancas = [.. retiradas];
        return
        [
            .. Conferir(bancas, dados.BancasComDesignacaoRegistrada, dados.BancasComDesignacaoEmMontagem, dados.AtosDasBancas, cronograma, etapas),
            .. bancas.SelectMany(banca => dados.PortariasComPessoasPorBanca.GetValueOrDefault(banca.Id, [])
                .Select(numero => RecusaPorPortaria(banca, numero))).Distinct(),
        ];
    }

    /// <remarks>
    /// Duas bancas que a unidade cadastrou ao lado da mesma origem podem ter o mesmo impedimento, com o mesmo texto e no mesmo ponto do
    /// documento: a recusa sai uma vez.
    /// </remarks>
    public static IReadOnlyList<FieldError> Conferir(IEnumerable<BancaRetirada> retiradas, IReadOnlySet<Guid> registradas, IReadOnlySet<Guid> emMontagem, AtosDasBancas atos, CronogramaDoProcesso? cronograma = null, EtapasDoProcesso? etapas = null)
    {
        ArgumentNullException.ThrowIfNull(retiradas);
        ArgumentNullException.ThrowIfNull(registradas);
        ArgumentNullException.ThrowIfNull(emMontagem);
        ArgumentNullException.ThrowIfNull(atos);
        return [.. retiradas.SelectMany(banca => DaBanca(banca, registradas, emMontagem, TiposDeAto(banca, atos, cronograma, etapas))).Distinct()];
    }

    private static IEnumerable<FieldError> DaBanca(
        BancaRetirada banca, IReadOnlySet<Guid> registradas, IReadOnlySet<Guid> emMontagem, List<string> tiposDeAto)
    {
        if (registradas.Contains(banca.Id) || emMontagem.Contains(banca.Id)) yield return Recusa(banca, registradas, emMontagem);
        if (tiposDeAto.Count > 0) yield return RecusaPorAto(banca, tiposDeAto);
    }

    private static FieldError RecusaPorPortaria(BancaRetirada banca, string numero) =>
        new(banca.Ponteiro, new DomainError(RetificacaoErrorCodes.BancaComPessoasNaPortariaNaoSai,
            $"A {banca.Citacao} não pode ser retirada, pois a portaria nº {numero} tem pessoas nesta análise e não se aplica a outra análise da mesma unidade."));

    private static FieldError RecusaPorAto(BancaRetirada banca, List<string> tipos) =>
        new(banca.Ponteiro, new DomainError(RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai,
            $"A {banca.Citacao} não pode ser retirada, pois já praticou ato: {string.Join(", ", tipos)}."));

    private static List<string> TiposDeAto(BancaRetirada banca, AtosDasBancas atos, CronogramaDoProcesso? cronograma, EtapasDoProcesso? etapas)
    {
        List<string> tipos = [.. AtosPorBanca(atos).Where(ato => ato.Bancas.Contains(banca.Id)).Select(static ato => ato.Tipo)];
        if (cronograma is null || etapas is null) return tipos;
        foreach ((_, Guid bancaId, Guid id) in BancaDaConsultaDoInep.EtapasAtendidas(cronograma, etapas))
            if (bancaId == banca.Id && atos.EtapasComEnvioOuNotaDoInep.Contains(id))
                tipos.Add($"envio ao INEP ou nota importada na etapa '{etapas.Etapas.First(e => e.Id == id).Nome}'");
        return tipos;
    }

    private static (IReadOnlySet<Guid> Bancas, string Tipo)[] AtosPorBanca(AtosDasBancas atos) =>
    [
        (atos.ComDecisaoDaHomologacao, "decisão da homologação das inscrições"),
        (atos.ComParecerDaClassificacao, "parecer da classificação"),
        (atos.ComApontamentoDeErro, "apontamento de erro na classificação"),
        (atos.ComPublicacao, "publicação"),
        (atos.ComEnvioAoInepGravado, "envio ao INEP gerado"),
        (atos.ComRecursoEncaminhado, "recebimento de recurso para julgar"),
    ];

    private static FieldError Recusa(BancaRetirada banca, IReadOnlySet<Guid> registradas, IReadOnlySet<Guid> emMontagem)
    {
        bool registrada = registradas.Contains(banca.Id);
        bool montagem = emMontagem.Contains(banca.Id);
        string designacoes = registrada && montagem ? "designação registrada vigente ou futura e designação em montagem"
            : registrada ? "designação registrada vigente ou futura" : "designação em montagem";
        return new FieldError(banca.Ponteiro, new DomainError(RetificacaoErrorCodes.BancaComDesignacaoNaoSai,
            $"A {banca.Citacao} não pode ser retirada, pois possui {designacoes}."));
    }
}
