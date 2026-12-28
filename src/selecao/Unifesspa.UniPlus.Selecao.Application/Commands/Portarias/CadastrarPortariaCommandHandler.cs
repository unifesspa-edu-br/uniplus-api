namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class CadastrarPortariaCommandHandler(
    AcessoAsPortarias acesso,
    IProcessoSeletivoRepository processos,
    IPortariaDeDesignacaoRepository portarias,
    IUnitOfWork unidade,
    TimeProvider relogio,
    IResolvedorFusoInstitucional fuso)
{
    public async Task<Result<PortariaCadastradaDto>> Handle(CadastrarPortariaCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<AnalisesComAcesso> aberto = await acesso.AbrirAsync(comando.ProcessoId, PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);
        if (aberto.IsFailure)
        {
            return Result<PortariaCadastradaDto>.Failure(aberto.Error!);
        }

        return await TravarAsync(comando, cancellationToken).ConfigureAwait(false);
    }

    // As análises valem as lidas depois da trava: até o fim da gravação a versão vigente do processo não muda.
    private async Task<Result<PortariaCadastradaDto>> TravarAsync(CadastrarPortariaCommand comando, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        await portarias.TravarNumeracaoAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        Result<AnalisesComAcesso> vigente = await acesso.AbrirAsync(comando.ProcessoId, PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);

        return vigente.IsFailure
            ? Result<PortariaCadastradaDto>.Failure(vigente.Error!)
            : await AutorizarAsync(comando, vigente.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PortariaCadastradaDto>> AutorizarAsync(
        CadastrarPortariaCommand comando, AnalisesComAcesso aberto, CancellationToken cancellationToken)
    {
        Result permitido = await acesso.ExigirAsync(
            comando.ProcessoId, aberto.Informadas(comando.Dados.Analises), PermissaoSelecao.BancasDesignar, cancellationToken)
            .ConfigureAwait(false);

        return permitido.IsFailure
            ? Result<PortariaCadastradaDto>.Failure(permitido.Error!)
            : await CadastrarNoDiaAsync(comando, aberto, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PortariaCadastradaDto>> CadastrarNoDiaAsync(
        CadastrarPortariaCommand comando, AnalisesComAcesso aberto, CancellationToken cancellationToken)
    {
        Result<DateOnly> hoje = fuso.DiaCivilDe(relogio.GetUtcNow());
        return hoje.IsFailure
            ? Result<PortariaCadastradaDto>.Failure(hoje.Error!)
            : await CadastrarAsync(comando, aberto, hoje.Value, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PortariaCadastradaDto>> CadastrarAsync(
        CadastrarPortariaCommand comando, AnalisesComAcesso aberto, DateOnly hoje, CancellationToken cancellationToken)
    {
        Result<PortariaDeDesignacao> portaria = PortariaDeDesignacao.Cadastrar(comando.ProcessoId, comando.Dados, hoje);
        bool repetido = PortariaDeDesignacao.NormalizarNumero(comando.Dados.Numero) is { IsSuccess: true } numero
            && await portarias.ExisteNumeroAsync(comando.ProcessoId, numero.Value!, null, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = RecusasDaPortaria.Juntar(portaria.Errors, aberto, comando.Dados, repetido);
        if (recusas.Length > 0)
        {
            return Result<PortariaCadastradaDto>.ValidationFailure(recusas);
        }

        await portarias.AdicionarAsync(portaria.Value!, cancellationToken).ConfigureAwait(false);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<PortariaCadastradaDto>.Success(new(portaria.Value!.Id));
    }
}
