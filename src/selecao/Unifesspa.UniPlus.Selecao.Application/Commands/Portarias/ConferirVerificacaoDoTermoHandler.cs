namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public static class ConferirVerificacaoDoTermoHandler
{
    public static async Task<IEnumerable<object>> Handle(
        ConferirVerificacaoDoTermo mensagem, ITermoAssinadoDaBancaRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(repository);
        TermoAssinadoDaBanca? termo = await repository.ObterAsync(mensagem.TermoId, cancellationToken).ConfigureAwait(false);
        return termo?.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao
            ? [PedidoDeVerificacaoDoArquivoEnviado.De(termo, DestinoDoResultado.TermosDaBanca), mensagem]
            : [];
    }
}
