namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class ListarPortariasQueryHandler(AcessoAsPortarias acesso, IPortariaDeDesignacaoRepository portarias)
{
    public async Task<Result<IReadOnlyList<PortariaNaListaDto>>> Handle(ListarPortariasQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        Result<AnalisesComAcesso> aberto = await acesso.AbrirAsync(consulta.ProcessoId, PermissaoSelecao.BancasConsultar, cancellationToken)
            .ConfigureAwait(false);
        return aberto.IsFailure
            ? Result<IReadOnlyList<PortariaNaListaDto>>.Failure(aberto.Error!)
            : await ListarAsync(consulta, aberto.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<PortariaNaListaDto>>> ListarAsync(
        ListarPortariasQuery consulta, AnalisesComAcesso aberto, CancellationToken cancellationToken)
    {
        PortariaDeDesignacao[] visiveis = [.. (await portarias.ListarSemPessoasAsync(consulta.ProcessoId, cancellationToken).ConfigureAwait(false))
            .Where(p => Visivel(p, aberto, consulta.AnaliseId))];
        ILookup<Guid, UsoDaPortaria> usos = await portarias.ListarUsosAsync([.. visiveis.Select(p => p.Id)], cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> pessoas = await portarias
            .ContarPessoasAsync(consulta.ProcessoId, aberto.Permitidas, cancellationToken).ConfigureAwait(false);

        return Result<IReadOnlyList<PortariaNaListaDto>>.Success([.. visiveis.Select(p =>
            Projetar(p, aberto, (pessoas.GetValueOrDefault(p.Id), usos[p.Id].Any(u => u.Registrada))))]);
    }

    private static bool Visivel(PortariaDeDesignacao portaria, AnalisesComAcesso acesso, Guid? analiseId) =>
        acesso.PelaQualAlcanca(portaria) is not null && (analiseId is not { } analise || portaria.AplicaSeA(analise));

    private static PortariaNaListaDto Projetar(
        PortariaDeDesignacao portaria, AnalisesComAcesso acesso, (int Pessoas, bool Registrada) situacao) => new(
        portaria.Id,
        portaria.Numero,
        portaria.Data,
        [.. acesso.Informadas(portaria.Analises.Select(a => a.AnaliseId))
            .Select(a => new AnaliseDaPortariaDto(a.AnaliseId, a.FaseId, a.EtapaId, a.Nome))],
        situacao.Pessoas,
        !situacao.Registrada);
}
