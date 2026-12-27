namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Kernel.Results;

using Queries.ProcessosSeletivos;

using Services;
using Services.DocumentoDaConfiguracao;

/// <summary>
/// O que a retificação lê do pedido antes de tomar a trava do processo: o documento da configuração e, quando a forma do pedido é
/// recusada, as ausências do edital e as recusas dos valores que ele traz (documento de outro processo, tipo do ato e anexos),
/// que não dependem do que foi recusado e por isso saem juntas. Os prazos, o ciclo recursal e o corte dependem do processo e da
/// trava, e só se conferem quando a forma é aceita.
/// </summary>
public sealed class LeituraDoPedidoDaRetificacao(
    LeituraDoDocumentoDaConfiguracao leituraDoDocumento,
    ConferenciaDoAtoEDoDocumento atoEDocumento,
    IProcessoSeletivoRepository processos,
    LeituraDoInstanteDoComando instantes)
{
    internal static string? TipoDeReferenciaAlterado(RetificacaoPeloDocumento retificacao) =>
        retificacao.Documento.Alteracoes.Itens.Any(item => item.Ponteiro == "/identificacao/tipoDeAtoDeReferenciaDaAnalise")
            ? retificacao.Documento.Declaracoes.Identificacao.TipoDeAtoDeReferenciaDaAnalise
            : null;

    internal Result<DocumentoLido> LerODocumento(string? configuracao) =>
        configuracao is null
            ? Result<DocumentoLido>.ValidationFailure([new FieldError("configuracao", new DomainError(
                CodigosDeValidacao.Obrigatorio, "Informe o documento da configuração com as alterações da retificação."))])
            : leituraDoDocumento.Ler(configuracao);

    /// <summary>As recusas do edital que se conferem sem a trava: as ausências, na ordem do pedido, e depois as dos valores presentes.</summary>
    internal async Task<IReadOnlyList<FieldError>> RecusasDoEditalAsync(RetificarProcessoSeletivoCommand command, CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> ausentes = AusenciasNaDeclaracaoDoEdital.Listar(command.Edital.DocumentoEditalId, command.Ato, command.Edital.Anexos);
        VersaoConfiguracao? atual = await processos.ObterVersaoAtualAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        InstanteDoComando? instante = InstanteDaSucessao(atual);
        IReadOnlyList<AnexoDoEdital> vigentes = atual is null ? [] : LeituraDoCertameEdital.AnexosDaVersaoQuandoLegiveis(atual);

        return [.. ausentes, .. await atoEDocumento.ConferirOPresenteAsync(command.ProcessoSeletivoId, command.Edital, command.Ato, instante, vigentes, cancellationToken).ConfigureAwait(false)];
    }

    // A versão que a retificação sucede é a corrente, a mesma que a leitura da base lê depois da trava, e não a vigente pelo relógio:
    // a versão que ainda não vigora também é sucedida. Sem versão corrente (o processo não existe ou não foi publicado) ou sem o fuso, o
    // tipo do ato não tem em que dia ser conferido. Anexos só são lidos quando a versão permite; a retificação responde depois da trava.
    private InstanteDoComando? InstanteDaSucessao(VersaoConfiguracao? atual)
    {
        Result<InstanteDoComando>? sucessao = atual is null ? null : instantes.LerNaSucessaoDe(atual);

        return sucessao is { IsSuccess: true } ? sucessao.Value : null;
    }
}
