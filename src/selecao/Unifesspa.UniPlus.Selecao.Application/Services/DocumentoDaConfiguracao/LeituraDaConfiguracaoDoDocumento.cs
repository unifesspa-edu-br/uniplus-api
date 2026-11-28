namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A leitura do documento inteiro, que passou pela forma: traduz o JSON para as declarações do domínio, junta os códigos que ele
/// cita, lê os modelos de documento do dono e os cadastros desses códigos uma vez e num instante único, sem consulta por item nem por chave do corpo, e entrega a
/// configuração que o domínio montou. A recusa de uma parte do documento não é falha daqui: viaja na origem da configuração lida, e
/// o Geo fora do ar vira causa na localidade, sem falhar a leitura. Só o que impede de ler os cadastros (o fuso institucional que o
/// runtime não reconhece) é falha.
/// </summary>
public sealed class LeituraDaConfiguracaoDoDocumento(
    LeituraDosCadastrosCitados cadastros, LeituraDosModelosCitados modelos, IOptions<ProvaPresencialOptions> provaPresencial)
{
    /// <param name="documento">O documento que passou pela forma.</param>
    /// <param name="donoDosModelos">O dono do documento, a quem os modelos citados pelas exigências foram enviados.</param>
    /// <param name="numeroDaVersaoQueNasce">O número da versão do edital em que entram os motivos de decisão do documento.</param>
    /// <param name="cancellationToken">O token de cancelamento.</param>
    public Task<Result<ConfiguracaoLida>> LerAsync(JsonObject documento, Guid donoDosModelos, int numeroDaVersaoQueNasce, CancellationToken cancellationToken) =>
        LerAsync(documento, donoDosModelos, numeroDaVersaoQueNasce, null, cancellationToken);

    /// <summary>Como a leitura sem instante, com os cadastros lidos no instante que o comando já leu, o mesmo da conferência e da gravação.</summary>
    /// <param name="instante">O instante único do comando; nulo lê o relógio uma vez.</param>
    public async Task<Result<ConfiguracaoLida>> LerAsync(
        JsonObject documento, Guid donoDosModelos, int numeroDaVersaoQueNasce, InstanteDoComando? instante, CancellationToken cancellationToken)
    {
        DeclaracoesDoDocumento declaracoes = DeclaracoesDoDocumentoLidas.De(documento);
        IReadOnlyDictionary<Guid, ModeloDeDocumento> modelosCitados = await modelos
            .LerAsync(donoDosModelos, declaracoes, cancellationToken).ConfigureAwait(false);
        Result<CadastrosCitadosNoDocumento> citados = await cadastros
            .LerAsync(CodigosCitadosNoDocumento.Em(declaracoes), modelosCitados, instante, cancellationToken).ConfigureAwait(false);

        return citados.IsFailure
            ? Result<ConfiguracaoLida>.Failure(citados.Error!)
            : Result<ConfiguracaoLida>.Success(ConfiguracaoLida.Ler(
                declaracoes, citados.Value!, numeroDaVersaoQueNasce, provaPresencial.Value.LimiteDeMunicipios));
    }
}
