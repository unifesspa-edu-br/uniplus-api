namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca da configuração vigente em que um ato pode ser exercido, com o que a ordena e a nomeia numa lista.</summary>
/// <param name="Ato">O ato da banca na versão lida.</param>
/// <param name="Ordem">A ordem da fase no cronograma.</param>
/// <param name="Rotulo">O rótulo do tipo da banca.</param>
/// <param name="Posicao">A posição da banca entre as do mesmo tipo.</param>
/// <param name="Citacao">Como a configuração cita a banca.</param>
internal sealed record BancaComAtoAutorizado(AtoAutorizadoDaBanca Ato, int Ordem, string Rotulo, int Posicao, string Citacao)
{
    /// <summary>
    /// As bancas dos atos apontados na configuração lida, na ordem da fase, do tipo e da posição. O processo sem versão vigente
    /// não tem banca; qualquer outra falha da leitura é devolvida.
    /// </summary>
    internal static Result<IReadOnlyList<BancaComAtoAutorizado>> DaLeitura(
        Result<ConfiguracaoVigente> leitura, Func<ConfiguracaoVigente, IReadOnlyList<AtoAutorizadoDaBanca>> atosDa)
    {
        if (leitura.IsSuccess)
            return Result<IReadOnlyList<BancaComAtoAutorizado>>.Success(Ordenadas(leitura.Value!.Configuracao, atosDa(leitura.Value!)));

        Result<IReadOnlyList<AtoAutorizadoDaBanca>> semVigente = ResolvedorDoAtoDaBancaDoInep.SemContextosOuRecusa(leitura.Error!);
        return semVigente.IsSuccess
            ? Result<IReadOnlyList<BancaComAtoAutorizado>>.Success([])
            : Result<IReadOnlyList<BancaComAtoAutorizado>>.Failure(semVigente.Error!);
    }

    private static IReadOnlyList<BancaComAtoAutorizado> Ordenadas(
        ConfiguracaoPublicada configuracao, IReadOnlyList<AtoAutorizadoDaBanca> atos) =>
        [.. atos.Select(ato => Montar(configuracao, ato))
            .OrderBy(c => c.Ordem).ThenBy(c => c.Rotulo, StringComparer.Ordinal).ThenBy(c => c.Posicao).ThenBy(c => c.Ato.Vinculos.BancaId)];

    private static BancaComAtoAutorizado Montar(ConfiguracaoPublicada configuracao, AtoAutorizadoDaBanca ato)
    {
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.First(f => f.Id == ato.Fase.FaseId);
        IEnumerable<BancaDeclarada> declaradas = fase.Declaracao().Bancas.Declaradas;
        if (ato.Vinculos.EtapaId is { } etapaId)
            declaradas = configuracao.Avaliacao.Etapas.First(e => e.Id == etapaId).Declaracao().Bancas.Declaradas;
        ChaveLocal chave = ato.Vinculos.EtapaId is { } id
            ? configuracao.Avaliacao.Etapas.First(e => e.Id == id).Bancas.First(b => b.Id == ato.Vinculos.BancaId).Chave
            : fase.BancasRequeridas.First(b => b.Id == ato.Vinculos.BancaId).Chave;
        BancaDeclarada banca = declaradas.First(b => b.Chave == chave);
        return new BancaComAtoAutorizado(ato, fase.Ordem, banca.Tipo.Codigo.Rotulo(), banca.PosicaoNoTipo, banca.Citacao);
    }
}
