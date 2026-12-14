namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As chaves da pré-análise apontam para destinos do mesmo processo e coerentes entre si: a etapa de conferência tem uma única
/// origem, fase ou etapa; a etapa de análise aponta para uma etapa de conferência; o formulário aponta para uma etapa; e nenhuma
/// referência volta a quem a fez. A etapa que declara as duas produtoras já recebe a recusa da própria declaração e não se
/// confere por produtora. A chave que cita fase ou etapa que a leitura do documento recusou não se julga: a causa é a da leitura.
/// Sem nenhuma chave declarada, nada se confere.
/// </summary>
internal static class ConferenciaDosVinculosDePreAnalise
{
    private const string Detalhe = "Ligue a análise à etapa de conferência e cada formulário à etapa que fornece seus dados. Não faça uma etapa depender dela mesma.";

    internal static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        FaseCronograma[] fases = [.. configuracao.Cronograma.CronogramaFases];
        EtapaProcesso[] etapas = [.. configuracao.Avaliacao.Etapas];
        FormularioProcesso[] formularios = [.. OrdemDaConfiguracao.Formularios(configuracao.Coleta.Formularios)];
        if (!HaVinculo(fases, etapas, formularios))
        {
            return [];
        }
        DestinosDoProcesso destinos = DestinosDoProcesso.De(configuracao, etapas);
        return [.. configuracao.Origem.NaOrdemDeOrigem("formularios", formularios.Length).SelectMany(i => DoFormulario(formularios[i], i, destinos, fases)),
            .. configuracao.Origem.NaOrdemDeOrigem("fases", fases.Length).SelectMany(i => DaFase(fases[i], i, destinos)),
            .. configuracao.Origem.NaOrdemDeOrigem("etapas", etapas.Length).SelectMany(i => DaEtapa(etapas[i], i, destinos, fases, etapas))];
    }

    private static bool HaVinculo(FaseCronograma[] fases, EtapaProcesso[] etapas, FormularioProcesso[] formularios) =>
        fases.Any(static f => f.EtapaDePreAnaliseChave is not null) || etapas.Any(static e => e.Vinculos.Declara)
        || formularios.Any(static f => f.EtapaProdutoraChave is not null);

    private static IEnumerable<FieldError> DaFase(FaseCronograma fase, int indice, DestinosDoProcesso destinos)
    {
        string? chave = fase.EtapaDePreAnaliseChave;
        if (chave is null || destinos.Indeterminada(DestinosDoProcesso.ListaDasEtapas, chave))
        {
            return [];
        }

        string? causa = !destinos.Etapas.TryGetValue(chave, out EtapaProcesso? destino) ? "não é de nenhuma etapa deste processo"
            : destino.Carater != CaraterEtapa.Conferencia ? "não é de uma etapa de conferência" : null;
        string lugar = $"na fase de nome-chave '{ValorCitadoNaRecusa.De(fase.Chave.Valor)}'";
        return causa is null ? [] : [Recusa($"fases[{indice}].{VinculosDaPreAnalise.CampoDaEtapaDePreAnalise}", chave, lugar, causa)];
    }

    private static IEnumerable<FieldError> DoFormulario(FormularioProcesso formulario, int indice, DestinosDoProcesso destinos, FaseCronograma[] fases)
    {
        string? chave = formulario.EtapaProdutoraChave;
        if (chave is null || destinos.Indeterminada(DestinosDoProcesso.ListaDasEtapas, chave))
        {
            return [];
        }

        string lugar = $"no formulário \"{ValorCitadoNaRecusa.De(formulario.Codigo.Valor)}\"";
        string? causa = destinos.Etapas.TryGetValue(chave, out EtapaProcesso? etapa)
            ? CausaDaFaseDoFormulario(formulario, etapa, fases, destinos)
            : destinos.Fases.Contains(chave) ? "é de fase, e só etapa produz formulário" : "não é de nenhuma etapa deste processo";

        return causa is null ? [] : [Recusa($"formularios[{indice}].{VinculosDaPreAnalise.CampoDaEtapaProdutora}", chave, lugar, causa)];
    }

    private static IEnumerable<FieldError> DaEtapa(EtapaProcesso etapa, int indice, DestinosDoProcesso destinos, FaseCronograma[] fases, EtapaProcesso[] etapas)
    {
        string lugar = $"na etapa de nome-chave '{ValorCitadoNaRecusa.De(etapa.Chave.Valor)}'";
        string caminho = $"etapas[{indice}]";
        bool conferencia = etapa.Carater == CaraterEtapa.Conferencia;

        return
        [
            .. ProdutoraObrigatoria(etapa, caminho, destinos, fases, etapas),
            .. ProdutorasDaEtapa(etapa, conferencia, caminho, lugar, destinos),
            .. PreAnaliseDaEtapa(etapa, conferencia, caminho, lugar, destinos),
        ];
    }

    private static string? CausaDaFaseDoFormulario(FormularioProcesso formulario, EtapaProcesso etapa, FaseCronograma[] fases, DestinosDoProcesso destinos)
    {
        FaseCronograma? fase = fases.FirstOrDefault(f => f.Id == formulario.FaseId);
        if (fase is null || etapa.FaseCodigo is null || destinos.Indeterminada(DestinosDoProcesso.ListaDasFases, fase.Chave.Valor)
            || !fases.Any(f => string.Equals(f.Codigo, etapa.FaseCodigo, StringComparison.Ordinal)))
        {
            return null;
        }

        return string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal) ? null
            : "pertence a uma etapa de outra fase; o formulário precisa estar na fase dessa etapa";
    }

    private static IEnumerable<FieldError> ProdutoraObrigatoria(EtapaProcesso etapa, string caminho, DestinosDoProcesso destinos, FaseCronograma[] fases, EtapaProcesso[] etapas)
    {
        string chave = etapa.Chave.Valor;
        if (etapa.Carater != CaraterEtapa.Conferencia || etapa.FaseProdutoraChave is not null || etapa.EtapaProdutoraChave is not null
            || destinos.Indeterminada(DestinosDoProcesso.ListaDasEtapas, chave))
        {
            return [];
        }

        bool indicada = fases.Any(f => f.EtapaDePreAnaliseChave == chave)
            || etapas.Any(e => e.Carater != CaraterEtapa.Conferencia && e.EtapaDePreAnaliseChave == chave);
        return indicada ? [new FieldError(caminho, new DomainError(ProcessoSeletivoErrorCodes.VinculoDePreAnaliseIncoerente,
            "A etapa de conferência precisa indicar a fase ou a etapa que fornece os dados."))] : [];
    }

    private static IEnumerable<FieldError> ProdutorasDaEtapa(EtapaProcesso etapa, bool conferencia, string caminho, string lugar, DestinosDoProcesso destinos)
    {
        VinculosDaPreAnalise vinculos = etapa.Vinculos;
        if (vinculos.RecusaDeProdutorasSimultaneas() is not null)
        {
            return [];
        }

        if (!conferencia)
        {
            return [.. SoNaConferencia(vinculos.FaseProdutoraChave, VinculosDaPreAnalise.CampoDaFaseProdutora, caminho, lugar),
                .. SoNaConferencia(vinculos.EtapaProdutoraChave, VinculosDaPreAnalise.CampoDaEtapaProdutora, caminho, lugar)];
        }

        return vinculos.FaseProdutoraChave is { } fase ? FaseExiste(fase, caminho, lugar, destinos)
            : vinculos.EtapaProdutoraChave is { } origem ? EtapaProdutora(etapa, origem, caminho, lugar, destinos) : [];
    }

    private static IEnumerable<FieldError> SoNaConferencia(string? chave, string campo, string caminho, string lugar) =>
        chave is null ? [] : [Recusa($"{caminho}.{campo}", chave, lugar, "só a etapa de conferência indica de onde vêm os dados")];

    private static IEnumerable<FieldError> FaseExiste(string chave, string caminho, string lugar, DestinosDoProcesso destinos) =>
        destinos.Fases.Contains(chave) || destinos.Indeterminada(DestinosDoProcesso.ListaDasFases, chave)
            ? []
            : [Recusa($"{caminho}.{VinculosDaPreAnalise.CampoDaFaseProdutora}", chave, lugar, "não é de nenhuma fase deste processo")];

    private static IEnumerable<FieldError> EtapaProdutora(EtapaProcesso etapa, string chave, string caminho, string lugar, DestinosDoProcesso destinos)
    {
        string campo = $"{caminho}.{VinculosDaPreAnalise.CampoDaEtapaProdutora}";
        if (destinos.Indeterminada(DestinosDoProcesso.ListaDasEtapas, chave))
        {
            return [];
        }

        return !destinos.Etapas.ContainsKey(chave)
            ? [Recusa(campo, chave, lugar, "não é de nenhuma etapa deste processo")]
            : destinos.FormaCircularidade(etapa.Chave.Valor, chave) ? [Recusa(campo, chave, lugar, "depende dela mesma, direta ou por outra etapa")] : [];
    }

    private static IEnumerable<FieldError> PreAnaliseDaEtapa(EtapaProcesso etapa, bool conferencia, string caminho, string lugar, DestinosDoProcesso destinos)
    {
        string? chave = etapa.EtapaDePreAnaliseChave;
        string campo = $"{caminho}.{VinculosDaPreAnalise.CampoDaEtapaDePreAnalise}";
        if (chave is null || destinos.Indeterminada(DestinosDoProcesso.ListaDasEtapas, chave))
        {
            return [];
        }

        string? causa = conferencia ? "a etapa de conferência não tem etapa de pré-análise" : destinos.Etapas.TryGetValue(chave, out EtapaProcesso? destino)
            ? CausaDoDestinoDaPreAnalise(etapa, destino, destinos)
            : "não é de nenhuma etapa deste processo";

        return causa is null ? [] : [Recusa(campo, chave, lugar, causa)];
    }

    private static string? CausaDoDestinoDaPreAnalise(EtapaProcesso etapa, EtapaProcesso destino, DestinosDoProcesso destinos) =>
        destino.Carater != CaraterEtapa.Conferencia ? "não é de uma etapa de conferência"
        : destinos.FormaCircularidade(etapa.Chave.Valor, destino.Chave.Valor) ? "depende dela mesma, direta ou por outra etapa"
        : null;

    private static FieldError Recusa(string campo, string chave, string lugar, string causa) =>
        new(campo, new DomainError(
            ProcessoSeletivoErrorCodes.VinculoDePreAnaliseIncoerente,
            $"O nome-chave '{ValorCitadoNaRecusa.De(chave)}' declarado {lugar} {causa}. {Detalhe}"));
}
