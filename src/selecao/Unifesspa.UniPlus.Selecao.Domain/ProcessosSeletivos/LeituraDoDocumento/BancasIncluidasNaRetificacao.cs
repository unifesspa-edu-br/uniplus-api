namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Bancas incluídas por chave da fase ou da etapa, com suas posições e recusas no documento.</summary>
public sealed record BancasIncluidasLidas(
    IReadOnlyDictionary<string, IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> DasFases,
    IReadOnlyDictionary<string, IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> DasEtapas,
    OrigemNoDocumento Origem)
{
    internal ConferenciasDasBancasPorChave ConferenciasDasFases => new(DasFases.Values.SelectMany(static bancas => bancas.Select(static banca => banca.Conferencia)));

    internal ConferenciasDasBancasPorChave ConferenciasDasEtapas => new(DasEtapas.Values.SelectMany(static bancas => bancas.Select(static banca => banca.Conferencia)));
}

/// <summary>Lê as bancas acrescentadas a fases e etapas que já pertencem ao processo.</summary>
public static class BancasIncluidasNaRetificacao
{
    public static BancasIncluidasLidas Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao, IReadOnlyList<BancaRetirada>? bancasRetiradas = null)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(configuracao);
        PartesNovasDaRetificacao novas = PartesNovasDaRetificacao.De(declaracoes, configuracao);
        Dictionary<string, IReadOnlyList<(BancaRequerida, int, ConferenciaDaBancaDeclarada)>> fases = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<(BancaDaEtapa, int, ConferenciaDaBancaDeclarada)>> etapas = new(StringComparer.Ordinal);
        List<ParteRecusada> recusas = [];
        RecusarChavesRetiradas(novas, configuracao, bancasRetiradas ?? [], recusas);
        LerFases(novas.FasesComBancasNovas, cadastros, configuracao, fases, recusas);
        LerEtapas(novas.EtapasComBancasNovas, cadastros, configuracao, etapas, recusas);
        return new(fases, etapas, OrigemNoDocumento.SoComPartesRecusadas(recusas));
    }

    private static void LerFases(IReadOnlyList<FaseNoDocumento> fases, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao,
        Dictionary<string, IReadOnlyList<(BancaRequerida, int, ConferenciaDaBancaDeclarada)>> lidas, List<ParteRecusada> recusas)
    {
        foreach (FaseNoDocumento fase in fases)
        {
            ValorLido<IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> leitura = LeituraDasBancasDaFase.Ler(fase.Bancas, cadastros);
            lidas.Add(fase.Chave, leitura.Valor);
            int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(f => f.Chave.Valor == fase.Chave);
            recusas.AddRange(Recusas(leitura.Recusas, "fases", posicao, fase.PosicaoNoDocumento));
        }
    }

    private static void LerEtapas(IReadOnlyList<EtapaNoDocumento> etapas, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao,
        Dictionary<string, IReadOnlyList<(BancaDaEtapa, int, ConferenciaDaBancaDeclarada)>> lidas, List<ParteRecusada> recusas)
    {
        foreach (EtapaNoDocumento etapa in etapas)
        {
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(e => e.Chave.Valor == etapa.Chave);
            EtapaProcesso existente = configuracao.Avaliacao.Etapas[posicao];
            ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> leitura = LeituraDasBancasDaEtapa.Ler(etapa.Bancas, cadastros, CaraterAceito(existente));
            lidas.Add(etapa.Chave, leitura.Valor);
            recusas.AddRange(Recusas(leitura.Recusas, "etapas", posicao, etapa.PosicaoNoDocumento));
        }
    }

    private static void RecusarChavesRetiradas(PartesNovasDaRetificacao novas, ConfiguracaoDeclarada configuracao, IReadOnlyList<BancaRetirada> bancasRetiradas, List<ParteRecusada> recusas)
    {
        HashSet<string> retiradas = configuracao.Cronograma.ChavesDasBancasRetiradas.Concat(configuracao.Avaliacao.ChavesDasBancasRetiradas)
            .Select(static chave => chave.Valor).Concat(bancasRetiradas.Select(static banca => banca.Banca.Valor)).ToHashSet(StringComparer.Ordinal);
        foreach (FaseNoDocumento fase in novas.FasesComBancasNovas.Concat(novas.Fases))
            recusas.AddRange(RecusasDasChaves(fase.Bancas, retiradas, "fases", "bancasRequeridas", fase.PosicaoNoDocumento,
                PosicaoDaFase(fase, novas, configuracao)));
        foreach (EtapaNoDocumento etapa in novas.EtapasComBancasNovas.Concat(novas.Etapas))
            recusas.AddRange(RecusasDasChaves(etapa.Bancas, retiradas, "etapas", "bancas", etapa.PosicaoNoDocumento,
                PosicaoDaEtapa(etapa, novas, configuracao)));
    }

    private static int PosicaoDaFase(FaseNoDocumento fase, PartesNovasDaRetificacao novas, ConfiguracaoDeclarada configuracao)
    {
        int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(item => item.Chave.Valor == fase.Chave);
        return posicao >= 0 ? posicao : configuracao.Cronograma.CronogramaFases.Count + novas.Fases.ToList().FindIndex(item => item.Chave == fase.Chave);
    }

    private static int PosicaoDaEtapa(EtapaNoDocumento etapa, PartesNovasDaRetificacao novas, ConfiguracaoDeclarada configuracao)
    {
        int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(item => item.Chave.Valor == etapa.Chave);
        return posicao >= 0 ? posicao : configuracao.Avaliacao.Etapas.Count + novas.Etapas.ToList().FindIndex(item => item.Chave == etapa.Chave);
    }

    private static IEnumerable<ParteRecusada> RecusasDasChaves(IReadOnlyList<BancaNoDocumento> bancas, HashSet<string> retiradas,
        string lista, string campo, int posicaoNoDocumento, int posicao) =>
        bancas.Where(banca => retiradas.Contains(banca.Chave)).Select(banca => new ParteRecusada(
            $"{lista}[{posicao}].{campo}", banca.Chave, banca.PosicaoNoDocumento,
            new FieldError($"/{(lista == "fases" ? "cronograma/fases" : "etapas")}/{posicaoNoDocumento}/{campo}/{banca.PosicaoNoDocumento}/chave",
                new DomainError(DocumentoDaConfiguracaoErrorCodes.ChaveRepetida, "Esta chave pertence a uma banca retirada e não pode ser reutilizada."))));

    private static CaraterEtapa? CaraterAceito(EtapaProcesso etapa) =>
        Enum.IsDefined(etapa.Carater) && CaraterDaEtapa.ValidarAdmitido(etapa.Carater, etapa.TipoEtapa.AdmitePontuacao,
            etapa.TipoEtapa.AdmiteEliminacao, etapa.TipoEtapa.Nome, etapa.TipoEtapa.AdmiteConferencia).Count == 0
            ? etapa.Carater : null;

    internal static IEnumerable<ParteRecusada> Recusas(IReadOnlyList<RecusaDaParte> recusas, string lista, int posicao, int posicaoNoDocumento) =>
        recusas.Select(recusa => new ParteRecusada(
            $"{lista}[{posicao}].{recusa.Parte}", recusa.Chave, recusa.PosicaoNoDocumento,
            new FieldError(PonteiroNoDocumento.Converter($"{lista}[{posicaoNoDocumento}].{recusa.Campo}", OrigemNoDocumento.Identidade), recusa.Erro)));
}
