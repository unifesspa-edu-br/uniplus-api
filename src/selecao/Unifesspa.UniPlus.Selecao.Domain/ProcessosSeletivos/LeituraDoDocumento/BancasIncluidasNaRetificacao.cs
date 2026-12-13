namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Bancas incluídas por chave da fase ou da etapa, com suas posições e recusas no documento.</summary>
public sealed record BancasIncluidasLidas(
    IReadOnlyDictionary<string, IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento)>> DasFases,
    IReadOnlyDictionary<string, IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento)>> DasEtapas,
    OrigemNoDocumento Origem);

/// <summary>Lê as bancas acrescentadas a fases e etapas que já pertencem ao processo.</summary>
public static class BancasIncluidasNaRetificacao
{
    public static BancasIncluidasLidas Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(configuracao);
        PartesNovasDaRetificacao novas = PartesNovasDaRetificacao.De(declaracoes, configuracao);
        Dictionary<string, IReadOnlyList<(BancaRequerida, int)>> fases = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<(BancaDaEtapa, int)>> etapas = new(StringComparer.Ordinal);
        List<ParteRecusada> recusas = [];
        LerFases(novas.FasesComBancasNovas, cadastros, configuracao, fases, recusas);
        LerEtapas(novas.EtapasComBancasNovas, cadastros, configuracao, etapas, recusas);
        return new(fases, etapas, OrigemNoDocumento.SoComPartesRecusadas(recusas));
    }

    private static void LerFases(IReadOnlyList<FaseNoDocumento> fases, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao,
        Dictionary<string, IReadOnlyList<(BancaRequerida, int)>> lidas, List<ParteRecusada> recusas)
    {
        foreach (FaseNoDocumento fase in fases)
        {
            ValorLido<IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento)>> leitura = LeituraDasBancasDaFase.Ler(fase.Bancas, cadastros);
            lidas.Add(fase.Chave, leitura.Valor);
            int posicao = configuracao.Cronograma.CronogramaFases.ToList().FindIndex(f => f.Chave.Valor == fase.Chave);
            recusas.AddRange(Recusas(leitura.Recusas, "fases", posicao, fase.PosicaoNoDocumento));
        }
    }

    private static void LerEtapas(IReadOnlyList<EtapaNoDocumento> etapas, CadastrosCitadosNoDocumento cadastros, ConfiguracaoDeclarada configuracao,
        Dictionary<string, IReadOnlyList<(BancaDaEtapa, int)>> lidas, List<ParteRecusada> recusas)
    {
        foreach (EtapaNoDocumento etapa in etapas)
        {
            ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento)>> leitura = LeituraDasBancasDaEtapa.Ler(etapa.Bancas, cadastros);
            lidas.Add(etapa.Chave, leitura.Valor);
            int posicao = configuracao.Avaliacao.Etapas.ToList().FindIndex(e => e.Chave.Valor == etapa.Chave);
            recusas.AddRange(Recusas(leitura.Recusas, "etapas", posicao, etapa.PosicaoNoDocumento));
        }
    }

    private static IEnumerable<ParteRecusada> Recusas(IReadOnlyList<RecusaDaParte> recusas, string lista, int posicao, int posicaoNoDocumento) =>
        recusas.Select(recusa => new ParteRecusada(
            $"{lista}[{posicao}].{recusa.Parte}", recusa.Chave, recusa.PosicaoNoDocumento,
            new FieldError(PonteiroNoDocumento.Converter($"{lista}[{posicaoNoDocumento}].{recusa.Campo}", OrigemNoDocumento.Identidade), recusa.Erro)));
}
