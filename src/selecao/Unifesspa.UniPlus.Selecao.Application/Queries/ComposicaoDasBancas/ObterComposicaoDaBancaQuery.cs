namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed record ObterComposicaoDaBancaQuery(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId) : IQuery<Result<ComposicaoDaBancaDto>>;

public sealed record ComposicaoDaBancaDto(DateTimeOffset ConsultadaEm, IReadOnlyList<DesignacaoDaComposicaoDto> Designacoes,
    IReadOnlyList<SubstituicaoDaPresidenciaDto> Substituicoes);

/// <param name="Nome">Nome informado pela unidade para exibição na lista; não é conferido contra a conta e não entra em nenhuma decisão. A pessoa é identificada por emissor e conta.</param>
public sealed record DesignacaoDaComposicaoDto(Guid DesignacaoId, string? Nome,
    CodigoComRotulo<TitularidadeNaBanca> Titularidade,
    CodigoComRotulo<FuncaoNaBanca> Funcao,
    DateTimeOffset VigenteDe, DateTimeOffset? VigenteAte,
    CodigoComRotulo<EstadoDaDesignacaoNaBanca> Estado, bool Vigente, string? Portaria,
    DateTimeOffset? DesignadaEm, DateTimeOffset? RevogadaEm);

public sealed record SubstituicaoDaPresidenciaDto(Guid Id, Guid DesignacaoSubstituidaId, Guid DesignacaoSubstitutaId,
    DateTimeOffset IniciadaEm, DateTimeOffset EncerradaEm, DateTimeOffset RegistradaEm);

public static class ObterComposicaoDaBancaQueryHandler
{
    public static async Task<Result<ComposicaoDaBancaDto>> Handle(ObterComposicaoDaBancaQuery query,
        IVerificadorDeAcesso acesso, IUnidadeDaFaseNaVersaoVigente fases, IComposicaoDaBancaRepository repositorio,
        TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(relogio);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), query.ProcessoId, query.FaseId, query.EtapaId, PermissaoSelecao.BancasConsultar,
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(query.BancaId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return Result<ComposicaoDaBancaDto>.Failure(resultadoDoAcesso.Error!); }
        ComposicaoDaBanca? composicao = await repositorio.ObterParaMutacaoAsync(query.ProcessoId, query.FaseId, query.EtapaId, query.BancaId, cancellationToken).ConfigureAwait(false);
        if (composicao is null) { return Result<ComposicaoDaBancaDto>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(query.BancaId)); }
        return Result<ComposicaoDaBancaDto>.Success(await ProjetarAsync(query.ProcessoId, composicao, repositorio, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false));
    }

    private static async Task<ComposicaoDaBancaDto> ProjetarAsync(Guid processoId, ComposicaoDaBanca composicao,
        IComposicaoDaBancaRepository repositorio, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. composicao.Designacoes.Where(d => d.PortariaId.HasValue).Select(d => d.PortariaId!.Value).Distinct()];
        IReadOnlyDictionary<Guid, string> portarias = await repositorio.ObterNumerosDasPortariasAsync(processoId, ids, cancellationToken).ConfigureAwait(false);
        DesignacaoDaComposicaoDto[] designacoes = [.. composicao.Designacoes.Select(d => Projetar(d, portarias, agora))];
        SubstituicaoDaPresidenciaDto[] substituicoes = [.. composicao.Substituicoes.Select(s => new SubstituicaoDaPresidenciaDto(
            s.Id, s.DesignacaoSubstituidaId, s.DesignacaoSubstitutaId, s.IniciadaEm, s.EncerradaEm, s.RegistradaEm))];
        return new(agora, designacoes, substituicoes);
    }

    private static DesignacaoDaComposicaoDto Projetar(DesignacaoNaBanca d, IReadOnlyDictionary<Guid, string> portarias, DateTimeOffset agora) =>
        new(d.Id, d.Pessoa.Nome, CodigoComRotulo<TitularidadeNaBanca>.De(d.Titularidade),
            CodigoComRotulo<FuncaoNaBanca>.De(d.FuncaoNaBanca), d.VigenteDe, d.VigenteAte,
            CodigoComRotulo<EstadoDaDesignacaoNaBanca>.De(d.Estado),
            d.VigenteEm(agora), d.PortariaId is Guid id && portarias.TryGetValue(id, out string? numero) ? numero : null,
            d.DesignadaEm, d.RevogadaEm);
}
