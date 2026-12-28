namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class IniciarEnvioDoTermoCommandHandler(
    AcessoAsPortarias acesso,
    ITermoAssinadoDaBancaRepository termos,
    IArmazenamentoDosTermosDaBanca armazenamento,
    AutoriaDoAto autoria,
    IUnitOfWork unidade)
{
    public async Task<Result<EnvioDoTermoDto>> Handle(IniciarEnvioDoTermoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<PortariaAberta> aberta = await acesso.AbrirPortariaAsync(comando.ProcessoId, comando.PortariaId, cancellationToken)
            .ConfigureAwait(false);
        if (aberta.IsFailure)
        {
            return Result<EnvioDoTermoDto>.Failure(aberta.Error!);
        }

        Result<TermoAssinadoDaBanca> pendente = TermoAssinadoDaBanca.IniciarPendente(new PedidoDeEnvioDoTermo(
            comando.ProcessoId, comando.PortariaId, comando.TamanhoBytes, autoria.Agora() + PrazosDoArquivoEnviado.Envio, autoria.Autora()));

        return pendente.IsFailure
            ? Result<EnvioDoTermoDto>.ValidationFailure([new FieldError("tamanhoBytes", pendente.Error!)])
            : await GravarAsync(pendente.Value!, cancellationToken).ConfigureAwait(false);
    }

    // A URL sai antes de gravar: se o armazenamento falhar, não fica termo pendente sem endereço.
    private async Task<Result<EnvioDoTermoDto>> GravarAsync(TermoAssinadoDaBanca termo, CancellationToken cancellationToken)
    {
        if (!armazenamento.Disponivel)
        {
            return Result<EnvioDoTermoDto>.Failure(PortariaErrors.ArmazenamentoDosTermosIndisponivel());
        }

        string url = await armazenamento
            .GerarUrlDeEnvioAsync(termo.ObjectKey, termo.TipoDeMidia, PrazosDoArquivoEnviado.Envio, cancellationToken)
            .ConfigureAwait(false);

        await termos.AdicionarAsync(termo, cancellationToken).ConfigureAwait(false);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result<EnvioDoTermoDto>.Success(new(termo.Id, new Uri(url, UriKind.Absolute), termo.ExpiraEm));
    }
}
