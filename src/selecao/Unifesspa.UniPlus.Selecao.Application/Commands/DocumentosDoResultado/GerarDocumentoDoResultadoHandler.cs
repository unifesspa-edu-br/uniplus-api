namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Wolverine.Attributes;

public static class GerarDocumentoDoResultadoHandler
{
    // A geração dura minutos e grava cada passo por conta própria: uma transação em volta dela seguraria as travas durante a conversão.
    [NonTransactional]
    public static Task Handle(GerarDocumentoDoResultado mensagem, GeracaoDoDocumentoDoResultado geracao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(geracao);
        return geracao.GerarAsync(mensagem.DocumentoId, cancellationToken);
    }
}
