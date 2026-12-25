namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs.Comprovantes;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

/// <summary>Registra o envio e a evidência correspondente, sem confirmar a transação do chamador.</summary>
public sealed class RegistroDoEnvioDaInscricao(
    IInscricaoRepository inscricoes,
    IComprovanteDaInscricaoRepository comprovantes,
    IGeradorDeNumeroInscricao numeros,
    ApuracaoDaConclusaoNoEnvio apuracao,
    IAplicacaoDaCorrecaoNoEnvio aplicacao,
    IHistoricoDosDocumentosNoEnvio historicoDosDocumentos)
{
    public async Task<Result<ReciboDaInscricaoDto>> RegistrarAsync(
        EnvioConferido envio, PrecondicaoIfMatch precondicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envio);
        IReadOnlyList<ArquivoConfirmado> arquivos = envio.Arquivos.Verificados();
        string numero = await numeros.ProximoAsync(cancellationToken).ConfigureAwait(false);
        Inscricao inscricao = envio.Entrada.Pedido.Inscricao;
        int revisaoOriginal = envio.Entrada.Pedido.RevisaoOriginal;
        int emitidos = (await comprovantes.ObterEmissoesAsync([inscricao.Id], cancellationToken).ConfigureAwait(false)).Count;
        Result<ComprovanteInscricao> submetido = Submeter(envio, numero, precondicao, arquivos);
        return submetido.IsFailure
            ? Result<ReciboDaInscricaoDto>.ValidationFailure(submetido.Errors)
            : await RegistrarEvidenciaAsync(envio, submetido.Value!, emitidos + 1, revisaoOriginal, arquivos, cancellationToken).ConfigureAwait(false);
    }

    private static Result<ComprovanteInscricao> Submeter(
        EnvioConferido envio, string numero, PrecondicaoIfMatch precondicao, IReadOnlyList<ArquivoConfirmado> arquivos)
    {
        EnvioPreparado pedido = envio.Entrada.Pedido;
        return pedido.Inscricao.Submeter(numero,
            PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(pedido.Request.OfertaCursoId, pedido.Request.OfertaCursoSegundaOpcaoId, pedido.Request.OfertaCursoListaDeEsperaId), pedido.Recebido.Respostas, pedido.Recebido.Grupos, pedido.Recebido.Aceites).ComAvaliacao(envio.Avaliacao.Formulario), envio.Admitidas,
            new ApuracaoDoEnvio(envio.Avaliacao, envio.Entrada.Derivados.Valores, DerivadosDoSistemaInscricao.DefinicoesDasRespostas, arquivos, new MunicipiosConferidos(envio.Municipios.Nomes, envio.Entrada.Endereco.Cidades, envio.Entrada.Derivados.Nomes), DatasDaIdade(envio))
            {
                ReferenciaDaFaixaEtaria = DerivadosDoSistemaInscricao.ReferenciaDaFaixaEtaria(pedido.Contexto.DatasDeReferenciaDosDados, pedido.Inscricao.Formulario),
                DocumentosAnexadosSemAceite = envio.Arquivos.AnexadosSemAceite(),
            }, precondicao, pedido.Instante);
    }

    private static Dictionary<string, DateOnly> DatasDaIdade(EnvioConferido envio)
    {
        string codigo = DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio;
        if (!envio.Entrada.Derivados.Valores.ContainsKey(codigo)) return new Dictionary<string, DateOnly>();
        DateOnly dia = envio.Entrada.Pedido.Inscricao.Formulario.DatasDeReferenciaDosDerivados.GetValueOrDefault(codigo, envio.Entrada.Envio.Dia);
        return new Dictionary<string, DateOnly>(StringComparer.Ordinal) { [codigo] = dia };
    }

    private async Task<Result<ReciboDaInscricaoDto>> RegistrarEvidenciaAsync(
        EnvioConferido envio, ComprovanteInscricao comprovante,
        int numeroDoComprovante, int revisaoOriginal, IReadOnlyList<ArquivoConfirmado> arquivos, CancellationToken cancellationToken)
    {
        EnvioPreparado pedido = envio.Entrada.Pedido;
        string[] formularios = [.. envio.Avaliacao.Documentos.CodigosDosFormulariosAvaliados.Select(static codigo => codigo.Valor)];
        await apuracao.RegistrarAsync(envio, envio.Avaliacao.Documentos.CodigosDosFormulariosAvaliados, cancellationToken).ConfigureAwait(false);
        await inscricoes.AtualizarAsync(pedido.Inscricao, formularios, pedido.Instante, revisaoOriginal, cancellationToken).ConfigureAwait(false);
        if (pedido.Correcoes is { Todas.Count: > 0 } correcoes)
        {
            await aplicacao.AplicarAsync(pedido.Inscricao.Id, correcoes, arquivos.Select(static a => a.ArquivoId).ToHashSet(),
                pedido.Contexto.Configuracao, pedido.Instante, cancellationToken).ConfigureAwait(false);
        }
        AutoriaDoEnvio autoria = new(pedido.Inscricao.Id, pedido.Inscricao.Titular.ContaId, pedido.Instante);
        await historicoDosDocumentos.RegistrarAsync(autoria, comprovante.Documentos, cancellationToken).ConfigureAwait(false);
        await comprovantes.AdicionarComprovanteAsync(comprovante, cancellationToken).ConfigureAwait(false);
        return Result<ReciboDaInscricaoDto>.Success(new ReciboDaInscricaoDto(
            pedido.Inscricao.Id, comprovante.NumeroInscricao, numeroDoComprovante, comprovante.Instante));
    }
}
