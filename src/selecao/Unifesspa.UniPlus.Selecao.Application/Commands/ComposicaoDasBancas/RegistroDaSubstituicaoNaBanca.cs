namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record RegistrarSubstituicaoNaBancaCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId,
    Guid BancaId, Guid SubstituidaId, Guid SubstitutaId, DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo) : ICommand<Result<Guid>>
{
    public override string ToString() => nameof(RegistrarSubstituicaoNaBancaCommand);
}

public sealed class RegistroDaSubstituicaoNaBancaHandler(IVerificadorDeAcesso acesso, IUnidadeDaFaseNaVersaoVigente fases,
    IComposicaoDaBancaRepository repositorio, AtuacoesDaSubstitutaNasBancas atuacoes, IUserContext usuario, TimeProvider relogio,
    IUnitOfWork unidade)
{
    private const string RestricaoDaSubstituida = "ex_substituicoes_na_banca_periodo";
    private const string RestricaoDaSubstituta = "ex_substituicoes_na_banca_substituta_periodo";

    public async Task<Result<Guid>> Handle(RegistrarSubstituicaoNaBancaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result resultadoDoAcesso = await AcessoAoProcesso.ExigirNaBancaAsync(
            (acesso, fases), comando.ProcessoId, comando.FaseId, comando.EtapaId, PermissaoSelecao.BancasDesignar,
            ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId), cancellationToken).ConfigureAwait(false);
        if (resultadoDoAcesso.IsFailure) { return Result<Guid>.Failure(resultadoDoAcesso.Error!); }
        ComposicaoDaBanca? composicao = await repositorio.ObterParaMutacaoAsync(comando.ProcessoId, comando.FaseId,
            comando.EtapaId, comando.BancaId, cancellationToken).ConfigureAwait(false);
        if (composicao is null) { return Result<Guid>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(comando.BancaId)); }
        return await RegistrarAposAcessoAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Guid>> RegistrarAposAcessoAsync(RegistrarSubstituicaoNaBancaCommand comando,
        ComposicaoDaBanca composicao, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        Result<AtuacaoEmBancaParalela.Contexto?> paralelas = await atuacoes.LerAsync(comando, composicao, cancellationToken).ConfigureAwait(false);
        if (paralelas.IsFailure) { return Result<Guid>.Failure(paralelas.Error!); }
        Result<PeriodoDaSubstituicao> conferencia = composicao.ConferirSubstituicao(comando.SubstituidaId,
            comando.SubstitutaId, comando.Inicio, comando.Fim, comando.Motivo, paralelas.Value);
        if (conferencia.IsFailure) { return Result<Guid>.ValidationFailure(conferencia.Errors); }
        TextoSensivelCifrado cifrado = await repositorio.CifrarMotivoAsync(TextoSensivel.Criar(comando.Motivo), cancellationToken).ConfigureAwait(false);
        Result<SubstituicaoNaBanca> resultado = composicao.RegistrarSubstituicao(comando.SubstituidaId, comando.SubstitutaId,
            conferencia.Value!, GravacaoDaComposicao.Autor(usuario), cifrado, instante);
        if (resultado.IsFailure) { return Result<Guid>.ValidationFailure(resultado.Errors); }
        repositorio.AdicionarSubstituicao(resultado.Value!);
        return await SalvarAsync(comando, resultado.Value!.Id, cancellationToken).ConfigureAwait(false);
    }


    private async Task<Result<Guid>> SalvarAsync(RegistrarSubstituicaoNaBancaCommand comando, Guid id, CancellationToken cancellationToken)
    {
        try
        {
            Result gravacao = await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
            return gravacao.IsFailure ? Result<Guid>.Failure(gravacao.Error!) : Result<Guid>.Success(id);
        }
        catch (Exception excecao) when (EhSobreposicao(excecao))
        {
            return RecusarSobreposicao(comando, excecao);
        }
    }

    private static bool EhSobreposicao(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) is RestricaoDaSubstituida or RestricaoDaSubstituta;

    private Result<Guid> RecusarSobreposicao(RegistrarSubstituicaoNaBancaCommand comando, Exception excecao)
    {
        unidade.DescartarAlteracoesNaoSalvas();
        Guid designacao = ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) == RestricaoDaSubstituida ? comando.SubstituidaId : comando.SubstitutaId;
        return Result<Guid>.Failure(ComposicaoDaBancaErrors.PeriodoSobreposto(designacao));
    }

}
