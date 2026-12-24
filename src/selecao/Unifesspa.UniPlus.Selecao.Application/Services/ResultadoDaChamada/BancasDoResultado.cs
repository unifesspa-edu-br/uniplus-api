namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca que avalia o mérito do resultado, com a fase ou etapa em que ela atua.</summary>
internal sealed record BancaDoResultado(Guid Id, TipoDeBancaCopiado Tipo, int PosicaoNoTipo, (Guid Id, string Nome) Lugar);

/// <summary>As bancas que avaliam o mérito de um resultado preliminar, na ordem do edital, cada uma com um nome que a distingue das outras.</summary>
internal sealed class BancasDoResultado
{
    private readonly BancaDoResultado[] _bancas;
    private readonly Func<Guid, string?> _nomeDadoPelaUnidade;

    internal BancasDoResultado(ItemDoResultado item, Func<Guid, string?> nomeDadoPelaUnidade)
    {
        _nomeDadoPelaUnidade = nomeDadoPelaUnidade;
        HashSet<Guid> deMerito = [.. item.Item.BancasDeMeritoIds];
        _bancas = [.. DaFase(item.Fase).Concat(item.Versao.Configuracao.Avaliacao.Etapas.SelectMany(DaEtapa)).Where(banca => deMerito.Contains(banca.Id))];
    }

    /// <summary>Todas as bancas, com zero na que ainda não recebeu nada da chamada.</summary>
    internal IReadOnlyList<BancaDoResultadoPreliminarDto> Com(IReadOnlyList<AvaliacoesDaBanca> contagens) =>
        [.. from banca in _bancas
            join contagem in contagens on banca.Id equals contagem.BancaId into daBanca
            let avaliacoes = daBanca.SingleOrDefault() ?? new AvaliacoesDaBanca(banca.Id, Total: 0, Concluidas: 0)
            select new BancaDoResultadoPreliminarDto(
                banca.Id, _nomeDadoPelaUnidade(banca.Id) ?? Nome(banca), avaliacoes.Total, avaliacoes.Concluidas, avaliacoes.Total - avaliacoes.Concluidas)];

    // A posição só distingue as bancas do mesmo lugar: quando o tipo está em mais de um, o nome diz também o lugar.
    private string Nome(BancaDoResultado banca)
    {
        BancaDoResultado[] doTipo = [.. _bancas.Where(outra => outra.Tipo.Codigo == banca.Tipo.Codigo)];
        string nome = doTipo.Count(outra => outra.Lugar.Id == banca.Lugar.Id) > 1
            ? string.Create(CultureInfo.InvariantCulture, $"{banca.Tipo.Nome} {banca.PosicaoNoTipo}")
            : banca.Tipo.Nome;

        return doTipo.Any(outra => outra.Lugar.Id != banca.Lugar.Id) ? $"{nome} ({banca.Lugar.Nome})" : nome;
    }

    private static IEnumerable<BancaDoResultado> DaFase(FaseCronograma fase) =>
        fase.BancasRequeridas.Select(banca => new BancaDoResultado(banca.Id, banca.Tipo, banca.PosicaoNoTipo, (fase.Id, fase.TipoFaseNome)));

    private static IEnumerable<BancaDoResultado> DaEtapa(EtapaProcesso etapa) =>
        etapa.Bancas.Select(banca => new BancaDoResultado(banca.Id, banca.Tipo, banca.PosicaoNoTipo, (etapa.Id, etapa.Nome)));
}
