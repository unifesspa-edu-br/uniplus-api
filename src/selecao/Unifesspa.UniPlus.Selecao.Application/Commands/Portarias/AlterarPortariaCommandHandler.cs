namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AlterarPortariaCommandHandler(
    AcessoAsPortarias acesso,
    IProcessoSeletivoRepository processos,
    IPortariaDeDesignacaoRepository portarias,
    IUnitOfWork unidade,
    TimeProvider relogio,
    IResolvedorFusoInstitucional fuso)
{
    public async Task<Result<RevisaoDoRegistro>> Handle(AlterarPortariaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnalisesComAcesso> aberto = await acesso.AbrirAsync(comando.ProcessoId, PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);
        if (aberto.IsFailure)
        {
            return Result<RevisaoDoRegistro>.Failure(aberto.Error!);
        }

        return await TravarAsync(comando, cancellationToken).ConfigureAwait(false);
    }

    // As análises valem as lidas depois da trava: até o fim da gravação a versão vigente do processo não muda.
    private async Task<Result<RevisaoDoRegistro>> TravarAsync(AlterarPortariaCommand comando, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        await portarias.TravarNumeracaoAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        Result<AnalisesComAcesso> vigente = await acesso.AbrirAsync(comando.ProcessoId, PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);

        return vigente.IsFailure
            ? Result<RevisaoDoRegistro>.Failure(vigente.Error!)
            : await AbrirPortariaAsync(comando, vigente.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RevisaoDoRegistro>> AbrirPortariaAsync(
        AlterarPortariaCommand comando, AnalisesComAcesso aberto, CancellationToken cancellationToken)
    {
        PortariaDeDesignacao? portaria = await acesso
                .AlcancaAsync(comando.ProcessoId, comando.PortariaId, aberto.Permitidas, cancellationToken).ConfigureAwait(false)
            ? await portarias.ObterParaAlteracaoAsync(comando.ProcessoId, comando.PortariaId, cancellationToken).ConfigureAwait(false)
            : null;

        return portaria is null || aberto.PelaQualAlcanca(portaria) is null
            ? Result<RevisaoDoRegistro>.Failure(PortariaErrors.NaoEncontrada())
            : await AutorizarAsync(comando, aberto, portaria, cancellationToken).ConfigureAwait(false);
    }

    // Acrescentar ou retirar uma análise exige a permissão na unidade dela: as das outras unidades voltam como estavam.
    private async Task<Result<RevisaoDoRegistro>> AutorizarAsync(
        AlterarPortariaCommand comando, AnalisesComAcesso aberto, PortariaDeDesignacao portaria, CancellationToken cancellationToken)
    {
        Result permitido = await acesso
            .ExigirAsync(comando.ProcessoId, aberto.AcrescentadasOuRetiradas(portaria, comando.Dados.Analises),
                PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);
        if (permitido.IsFailure)
        {
            return Result<RevisaoDoRegistro>.Failure(permitido.Error!);
        }

        Result atual = new RevisaoDoRegistro(portarias.ObterVersaoDaLinha(portaria))
            .Conferir(comando.Precondicao, PortariaErrors.RevisaoNaoInformada(), PortariaErrors.Desatualizada());
        return atual.IsFailure
            ? Result<RevisaoDoRegistro>.Failure(atual.Error!)
            : await AlterarAsync(comando, aberto, portaria, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RevisaoDoRegistro>> AlterarAsync(
        AlterarPortariaCommand comando, AnalisesComAcesso aberto, PortariaDeDesignacao portaria, CancellationToken cancellationToken)
    {
        RestricoesDaAlteracao restricoes = await RestricoesAsync(comando, aberto, portaria, cancellationToken).ConfigureAwait(false);
        Result<DateOnly> dia = fuso.DiaCivilDe(relogio.GetUtcNow());
        if (dia.IsFailure)
        {
            return Result<RevisaoDoRegistro>.Failure(dia.Error!);
        }

        DateOnly hoje = dia.Value;
        bool repetido = await NumeroRepetidoAsync(comando, portaria, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = RecusasDaPortaria.Juntar(
            portaria.ConferirAlteracao(comando.Dados, restricoes, hoje).Errors, aberto, comando.Dados, repetido);
        return recusas.Length > 0
            ? Result<RevisaoDoRegistro>.ValidationFailure(recusas)
            : await GravarAsync(comando, portaria, restricoes, hoje, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> NumeroRepetidoAsync(
        AlterarPortariaCommand comando, PortariaDeDesignacao portaria, CancellationToken cancellationToken) =>
        PortariaDeDesignacao.NormalizarNumero(comando.Dados.Numero) is { IsSuccess: true } numero
        && await portarias.ExisteNumeroAsync(comando.ProcessoId, numero.Value!, portaria.Id, cancellationToken).ConfigureAwait(false);

    private async Task<RestricoesDaAlteracao> RestricoesAsync(
        AlterarPortariaCommand comando, AnalisesComAcesso aberto, PortariaDeDesignacao portaria, CancellationToken cancellationToken)
    {
        ILookup<Guid, UsoDaPortaria> usos = await portarias.ListarUsosAsync([portaria.Id], cancellationToken).ConfigureAwait(false);
        return RestricoesDaPortariaEmUso.Apurar(portaria, usos[portaria.Id], aberto, comando.Dados.Analises);
    }

    private async Task<Result<RevisaoDoRegistro>> GravarAsync(
        AlterarPortariaCommand comando, PortariaDeDesignacao portaria, RestricoesDaAlteracao restricoes, DateOnly hoje,
        CancellationToken cancellationToken)
    {
        _ = portaria.Alterar(comando.Dados, restricoes, hoje);
        portarias.MarcarAlterada(portaria);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<RevisaoDoRegistro>.Success(new RevisaoDoRegistro(portarias.ObterVersaoDaLinha(portaria)));
    }
}
