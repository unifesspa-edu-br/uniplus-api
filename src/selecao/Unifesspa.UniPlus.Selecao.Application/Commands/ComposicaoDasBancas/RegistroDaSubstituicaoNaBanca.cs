namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A pessoa que só consta na portaria geral e passa a substituir: o emissor, a conta e o nome informado pela unidade, e a
/// portaria que a fundamenta.
/// </summary>
public sealed record SuplenteDaPortaria(string Emissor, string ContaId, string? Nome, string? NumeroDaPortaria)
{
    public override string ToString() => nameof(SuplenteDaPortaria);
}

public sealed record SubstitutaIndicada(Guid? DesignacaoId, SuplenteDaPortaria? SuplenteDaPortaria);

public sealed record DadosDaSubstituicao(DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo)
{
    public override string ToString() => nameof(DadosDaSubstituicao);
}

/// <summary>
/// Registra a substituição de um titular. A substituta é informada pela designação já existente na banca ou, no lugar dela,
/// pelos dados do suplente que só consta na portaria geral; exatamente uma das duas.
/// </summary>
public sealed record RegistrarSubstituicaoNaBancaCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId,
    Guid BancaId, Guid SubstituidaId, SubstitutaIndicada Substituta, DadosDaSubstituicao Dados) : ICommand<Result<Guid>>
{
    public override string ToString() => nameof(RegistrarSubstituicaoNaBancaCommand);
}

public sealed class RegistroDaSubstituicaoNaBancaHandler(ComposicaoDaBancaSobTrava sobTrava, IComposicaoDaBancaRepository repositorio,
    SubstituicaoComDesignacaoExistente designacaoExistente, SubstituicaoComSuplenteDaPortaria suplenteDaPortaria, IUnitOfWork unidade)
{
    public async Task<Result<Guid>> Handle(RegistrarSubstituicaoNaBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<ComposicaoDaBanca> aberta = await sobTrava.AbrirDesignacoesComAsParalelasAsync(
            new(comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId),
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId), cancellationToken).ConfigureAwait(false);
        if (aberta.IsFailure) { return Result<Guid>.Failure(aberta.Error!); }
        if ((comando.Substituta.DesignacaoId is null) == (comando.Substituta.SuplenteDaPortaria is null)) { return FormaDoPedidoRecusada(comando); }
        return await (comando.Substituta.SuplenteDaPortaria is null ? RegistrarComDesignacaoExistenteAsync(comando, aberta.Value!, cancellationToken) :
            RegistrarComSuplenteDaPortariaAsync(comando, aberta.Value!, cancellationToken)).ConfigureAwait(false);
    }

    private static Result<Guid> FormaDoPedidoRecusada(RegistrarSubstituicaoNaBancaCommand comando) =>
        Result<Guid>.ValidationFailure([new("designacaoSubstitutaId", ComposicaoDaBancaErrors.FormaDaSubstitutaInvalida()),
            .. SubstituicoesDaBanca.ConferirPeriodoEMotivo(comando.Dados.Inicio, comando.Dados.Fim, comando.Dados.Motivo)]);

    private async Task<Result<Guid>> RegistrarComSuplenteDaPortariaAsync(RegistrarSubstituicaoNaBancaCommand comando,
        ComposicaoDaBanca composicao, CancellationToken cancellationToken)
    {
        Result<SubstituicaoComSuplenteDaPortaria.Preparada> preparada = await suplenteDaPortaria.PrepararAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
        if (preparada.IsFailure) { return Result<Guid>.ValidationFailure(preparada.Errors); }
        repositorio.Adicionar(preparada.Value!.Suplente);
        repositorio.AdicionarSubstituicao(preparada.Value.Substituicao);
        return await SalvarAsync((comando.SubstituidaId, preparada.Value.Suplente.Id), preparada.Value.Substituicao.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Guid>> RegistrarComDesignacaoExistenteAsync(RegistrarSubstituicaoNaBancaCommand comando,
        ComposicaoDaBanca composicao, CancellationToken cancellationToken)
    {
        Result<SubstituicaoNaBanca> preparada = await designacaoExistente.PrepararAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
        if (preparada.IsFailure) { return Result<Guid>.ValidationFailure(preparada.Errors); }
        repositorio.AdicionarSubstituicao(preparada.Value!);
        return await SalvarAsync((comando.SubstituidaId, comando.Substituta.DesignacaoId!.Value), preparada.Value!.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Guid>> SalvarAsync((Guid Substituida, Guid Substituta) designacoes, Guid id, CancellationToken cancellationToken)
    {
        try
        {
            Result gravacao = await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
            return gravacao.IsFailure ? Result<Guid>.Failure(gravacao.Error!) : Result<Guid>.Success(id);
        }
        catch (Exception excecao) when (RecusaDaGravacaoDasDesignacoes.Erro(excecao, designacoes) is { } erro)
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<Guid>.Failure(erro);
        }
    }
}
