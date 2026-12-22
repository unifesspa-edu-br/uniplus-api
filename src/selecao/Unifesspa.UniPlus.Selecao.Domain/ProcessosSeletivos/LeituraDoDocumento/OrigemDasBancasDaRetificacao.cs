namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Reúne as origens das bancas de cada fase e etapa que o documento da retificação traz, mudem elas ou não: a configuração guarda as
/// bancas na ordem oficial, e a recusa de uma conferência aponta a posição enviada.
/// </summary>
public static class OrigemDasBancasDaRetificacao
{
    /// <summary>Reúne as recusas e as posições das bancas na configuração resultante; as listas que <paramref name="dasInclusoes"/> já guarda não se repetem.</summary>
    public static OrigemNoDocumento Das(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao, BancasIncluidasLidas? incluidas, BancasMantidasLidas? mantidas,
        OrigemNoDocumento? dasInclusoes = null)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(configuracao);
        OrigemNoDocumento posicoes = ListasDasPartesNaRetificacao.Origem([.. DasFases(documento, configuracao), .. DasEtapas(documento, configuracao)], dasInclusoes);
        return OrigemNoDocumento.Reunir([posicoes, incluidas?.Origem ?? OrigemNoDocumento.Identidade, mantidas?.Origem ?? OrigemNoDocumento.Identidade]);
    }

    private static IEnumerable<(string Lista, IReadOnlyList<int> Posicoes)> DasFases(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao) =>
        ListasDasPartesNaRetificacao.FasesDoDocumento(documento, configuracao).Select(static par => (
            $"{par.Lugar}.{FaseDeclarada.ListaDasBancasRequeridas}",
            Posicoes(par.Fase.BancasRequeridas.Select(static banca => banca.Chave.Valor), par.Enviada.Bancas)));

    private static IEnumerable<(string Lista, IReadOnlyList<int> Posicoes)> DasEtapas(DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao) =>
        ListasDasPartesNaRetificacao.EtapasDoDocumento(documento, configuracao).Select(static par => (
            $"{par.Lugar}.{EtapaDeclarada.ListaDasBancas}",
            Posicoes(par.Etapa.Bancas.Select(static banca => banca.Chave.Valor), par.Enviada.Bancas)));

    private static IReadOnlyList<int> Posicoes(IEnumerable<string> chaves, IReadOnlyList<BancaNoDocumento> bancas)
    {
        int ausentes = 0;
        return [.. chaves.Select(chave => bancas.FirstOrDefault(banca => banca.Chave == chave)?.PosicaoNoDocumento ?? bancas.Count + ausentes++)];
    }
}
