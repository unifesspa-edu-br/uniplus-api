namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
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

public sealed class RegistroDaSubstituicaoNaBancaHandler(IVerificadorDeAcesso acesso, IUnidadeDaFaseNaVersaoVigente fases,
    IComposicaoDaBancaRepository repositorio, AtuacoesDaSubstitutaNasBancas atuacoes, AutoriaDoAto autoria,
    SubstituicaoComSuplenteDaPortaria suplenteDaPortaria, IUnitOfWork unidade)
{
    public async Task<Result<Guid>> Handle(RegistrarSubstituicaoNaBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), (comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId), PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return Result<Guid>.Failure(resultadoDoAcesso.Error!); }
        ComposicaoDaBanca? composicao = await repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(comando.ProcessoId, comando.FaseId,
            comando.EtapaId, comando.BancaId, cancellationToken).ConfigureAwait(false);
        if (composicao is null) { return Result<Guid>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId)); }
        if ((comando.Substituta.DesignacaoId is null) == (comando.Substituta.SuplenteDaPortaria is null)) { return FormaDoPedidoRecusada(comando); }
        return await (comando.Substituta.SuplenteDaPortaria is null ? RegistrarAposAcessoAsync(comando, composicao, cancellationToken) :
            RegistrarComSuplenteDaPortariaAsync(comando, composicao, cancellationToken)).ConfigureAwait(false);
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

    private async Task<Result<Guid>> RegistrarAposAcessoAsync(RegistrarSubstituicaoNaBancaCommand comando,
        ComposicaoDaBanca composicao, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = autoria.Agora();
        Guid substituta = comando.Substituta.DesignacaoId!.Value;
        Result<AtuacaoEmBancaParalela.Contexto?> paralelas = await atuacoes.LerAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
        if (paralelas.IsFailure) { return Result<Guid>.Failure(paralelas.Error!); }
        Result<PeriodoDaSubstituicao> conferencia = composicao.ConferirSubstituicao(comando.SubstituidaId,
            substituta, comando.Dados.Inicio, comando.Dados.Fim, comando.Dados.Motivo, paralelas.Value);
        if (conferencia.IsFailure) { return Result<Guid>.ValidationFailure(conferencia.Errors); }
        TextoSensivelCifrado cifrado = await repositorio.CifrarMotivoAsync(TextoSensivel.Criar(comando.Dados.Motivo), cancellationToken).ConfigureAwait(false);
        Result<SubstituicaoNaBanca> resultado = composicao.RegistrarSubstituicao(comando.SubstituidaId, substituta,
            conferencia.Value!, autoria.Autora(), cifrado, instante);
        if (resultado.IsFailure) { return Result<Guid>.ValidationFailure(resultado.Errors); }
        repositorio.AdicionarSubstituicao(resultado.Value!);
        return await SalvarAsync((comando.SubstituidaId, substituta), resultado.Value!.Id, cancellationToken).ConfigureAwait(false);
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
