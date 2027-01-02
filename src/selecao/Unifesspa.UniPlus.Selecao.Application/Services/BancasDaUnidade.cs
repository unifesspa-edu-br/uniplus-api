namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas que a unidade cadastrou sem retificar o edital, e o ponto único que as acrescenta à configuração publicada que a operação
/// lê. Não serve à exportação, à retificação, à publicação do edital, ao painel nem à inscrição, que leem só o que o edital declara.
/// </summary>
internal sealed class BancasDaUnidade
{
    private readonly IReadOnlyList<BancaNoCadastroDaUnidade> _bancas;

    private BancasDaUnidade(IReadOnlyList<BancaNoCadastroDaUnidade> bancas) => _bancas = bancas;

    internal static BancasDaUnidade Nenhuma { get; } = new([]);

    internal static async Task<BancasDaUnidade> LerAsync(
        IProcessoSeletivoRepository processos, Guid processoSeletivoId, CancellationToken cancellationToken) =>
        new(await processos.ListarBancasNoCadastroDaUnidadeAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false));

    /// <summary>O nome que a unidade deu à banca; nulo quando não deu nenhum.</summary>
    internal string? NomeDa(Guid bancaId) => Buscar(bancaId)?.Nome;

    /// <summary>O nome que a unidade deu à banca ou, sem ele, a citação dela na configuração.</summary>
    internal string NomeOuCitacaoDe(BancaDeclarada banca) => NomeDa(banca.Id) ?? banca.Citacao;

    /// <summary>A banca que o edital declara: a origem da que a unidade cadastrou, ou a própria banca.</summary>
    internal Guid DeclaradaNoEdital(Guid bancaId) => Buscar(bancaId)?.BancaDeOrigemId ?? bancaId;

    /// <summary>
    /// Acrescenta cada banca cadastrada à fase ou à etapa em que a configuração declara a origem dela, com as mesmas regras e depois das
    /// bancas do edital. A que não tem a origem na configuração fica de fora, e a que já está nela não se repete.
    /// </summary>
    /// <param name="configuracao">A configuração recém-lida do documento congelado, que só quem chama usa: é ela que muda.</param>
    internal void AcrescentarA(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        foreach (FaseCronograma fase in configuracao.Cronograma.CronogramaFases)
        {
            BancaRequerida[] daFase = [.. QueFaltamEm(fase.BancasRequeridas).Select(static par => par.Origem.ComAsMesmasRegras(par.BancaId))];
            if (daFase.Length > 0) fase.IncluirBancas(daFase);
        }

        foreach (EtapaProcesso etapa in configuracao.Avaliacao.Etapas)
        {
            BancaDaEtapa[] daEtapa = [.. QueFaltamEm(etapa.Bancas).Select(static par => par.Origem.ComAsMesmasRegras(par.BancaId))];
            if (daEtapa.Length > 0) etapa.IncluirBancas(daEtapa);
        }
    }

    private BancaNoCadastroDaUnidade? Buscar(Guid bancaId) => _bancas.FirstOrDefault(banca => banca.BancaId == bancaId);

    private IEnumerable<(TBanca Origem, Guid BancaId)> QueFaltamEm<TBanca>(IEnumerable<TBanca> doLugar)
        where TBanca : EntityBase
    {
        Dictionary<Guid, TBanca> presentes = doLugar.ToDictionary(static banca => banca.Id);
        foreach (BancaNoCadastroDaUnidade banca in _bancas.Where(banca => !presentes.ContainsKey(banca.BancaId)))
        {
            if (banca.BancaDeOrigemId is { } origemId && presentes.TryGetValue(origemId, out TBanca? origem))
                yield return (origem, banca.BancaId);
        }
    }
}
