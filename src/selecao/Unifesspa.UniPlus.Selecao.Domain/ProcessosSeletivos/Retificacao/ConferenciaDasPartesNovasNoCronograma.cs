namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

/// <summary>Recusa fase nova já iniciada e etapa nova em fase iniciada. Banca nova só é recusada em fase concluída; fases não iniciadas e em andamento a aceitam.</summary>
internal static class ConferenciaDasPartesNovasNoCronograma
{
    internal static IEnumerable<FieldError> BancasDasFases(IEnumerable<FaseCronograma> fases, AndamentoDasFases andamento, OrigemNoDocumento origem) =>
        OrdemDaConfiguracao.Fases(fases).SelectMany((fase, posicao) =>
        {
            FaseCronograma? publicada = andamento.FasesDaBase.FirstOrDefault(f => f.Chave.Valor == fase.Chave.Valor);
            return publicada is null || andamento.Da(publicada) != AndamentoDaFase.Concluida ? [] :
                fase.BancasRequeridas.Select((banca, indice) => (banca, indice))
                    .Where(par => !publicada.BancasRequeridas.Any(b => b.Chave.Valor == par.banca.Chave.Valor))
                    .Select(par => RecusaDaBanca($"fases[{posicao}].bancasRequeridas[{par.indice}]", publicada))
                    .Concat(BancasRecusadas($"fases[{posicao}].bancasRequeridas", publicada, origem, IdentificacaoDosItensDaCausa.IdentificadorDaFase(fase)));
        });

    internal static IEnumerable<FieldError> BancasDasEtapas(IEnumerable<EtapaProcesso> etapas, AndamentoDasFases andamento, OrigemNoDocumento origem) =>
        OrdemDaConfiguracao.Etapas(etapas).SelectMany((etapa, posicao) =>
        {
            EtapaProcesso? publicada = andamento.EtapasDaBase.FirstOrDefault(e => e.Chave.Valor == etapa.Chave.Valor);
            FaseCronograma? fase = FaseDaBaseDaEtapa(etapa, andamento);
            return publicada is null || fase is null || andamento.Da(fase) != AndamentoDaFase.Concluida ? [] :
                etapa.Bancas.Select((banca, indice) => (banca, indice))
                    .Where(par => !publicada.Bancas.Any(b => b.Chave.Valor == par.banca.Chave.Valor))
                    .Select(par => RecusaDaBanca($"etapas[{posicao}].bancas[{par.indice}]", fase))
                    .Concat(BancasRecusadas($"etapas[{posicao}].bancas", fase, origem, IdentificacaoDosItensDaCausa.IdentificadorDaEtapa(etapa)));
        });

    private static IEnumerable<FieldError> BancasRecusadas(string lista, FaseCronograma fase, OrigemNoDocumento origem, IdentificadorDoItem identificador) =>
        origem.PartesRecusadas.Where(parte => parte.Caminho == lista && parte.PosicaoDeOrigem.HasValue)
            .Select(parte => parte.PosicaoDeOrigem!.Value).Distinct()
            .Select(posicao => RecusaDaBanca($"{PonteiroNoDocumento.Converter(lista, origem)}/{posicao}", fase, identificador));

    private static FieldError RecusaDaBanca(string campo, FaseCronograma fase, IdentificadorDoItem? identificador = null) =>
        Recusa(campo, RetificacaoErrorCodes.BancaNovaEmFaseConcluida,
            $"A fase {fase.Citacao} já foi concluída; uma banca nova nela não pode ser incluída na retificação.")
            with { Identificadores = identificador is null ? null : [identificador] };

    internal static IEnumerable<FieldError> Fases(IEnumerable<FaseCronograma> fases, AndamentoDasFases andamento) =>
        OrdemDaConfiguracao.Fases(fases)
            .Select(static (fase, posicao) => (Fase: fase, Posicao: posicao))
            .Where(par => !andamento.FasesDaBase.Any(fase => fase.Chave.Valor == par.Fase.Chave.Valor)
                && par.Fase.Inicio is { } inicio && inicio <= andamento.Dados.Instante)
            .Select(par => Recusa($"fases[{par.Posicao}].inicio", RetificacaoErrorCodes.FaseNovaJaIniciada,
                "A fase nova precisa começar depois do momento da retificação."));

    internal static IEnumerable<FieldError> Etapas(IEnumerable<EtapaProcesso> etapas, AndamentoDasFases andamento) =>
        OrdemDaConfiguracao.Etapas(etapas)
            .Select(static (etapa, posicao) => (Etapa: etapa, Posicao: posicao))
            .Where(par => !andamento.EtapasDaBase.Any(etapa => etapa.Chave.Valor == par.Etapa.Chave.Valor))
            .Select(par => RecusaDaEtapa(par.Etapa, par.Posicao, andamento))
            .OfType<FieldError>();

    private static FieldError? RecusaDaEtapa(EtapaProcesso etapa, int posicao, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = FaseDaBaseDaEtapa(etapa, andamento);
        string? mensagem = fase is null ? null : andamento.Da(fase) switch
        {
            AndamentoDaFase.Concluida => "A etapa nova não pode entrar numa fase que já terminou.",
            AndamentoDaFase.EmAndamento => "A etapa nova não pode entrar numa fase que já está em andamento.",
            _ => null,
        };
        return mensagem is null ? null : Recusa($"etapas[{posicao}].faseCodigo", RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, mensagem);
    }

    private static FaseCronograma? FaseDaBaseDaEtapa(EtapaProcesso etapa, AndamentoDasFases andamento) =>
        andamento.FasesDaBase.FirstOrDefault(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal));

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
