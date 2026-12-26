namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Diz, a quem abre o cadastro, o que o registro do parecer recusaria agora pela situação do cadastro e da inscrição e, sem recusa delas,
/// os documentos que a pessoa não pode abrir. Lê sem bloqueios, pelas mesmas regras do registro, e não grava nada: quem decide é o registro.
/// </summary>
public sealed class ImpedimentosDoParecer(
    ConferenciaDoEstadoParaOParecer conferencia, ConferenciaDaInscricaoDoCadastro inscricao, TimeProvider relogio)
{
    /// <summary>Sem erro e com o valor nulo quando o cadastro é decidido por votação: o que impede o parecer sai na consulta da votação.</summary>
    internal async Task<Result<IReadOnlyList<ImpedimentoDoParecerDto>?>> ListarAsync(AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor,
        CadastroRecebido cadastro, ConteudoDoCadastro conteudo, CancellationToken cancellationToken)
    {
        if (leitor.DecidePorVotacao(cadastro.Encaminhamento))
        {
            return Result<IReadOnlyList<ImpedimentoDoParecerDto>?>.Success(null);
        }

        Result<SituacaoParaOParecer> situacao = await conferencia
            .LerSituacaoAsync(ato, cadastro.Encaminhamento, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure) return Result<IReadOnlyList<ImpedimentoDoParecerDto>?>.Failure(situacao.Error!);

        DomainError? cancelada = await inscricao
            .RecusaDaCanceladaAsync(cadastro.Encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ImpedimentoDoParecerDto>?>.Success(De(situacao.Value!, cancelada, leitor, cadastro, conteudo));
    }

    // Como no registro, os documentos só contam para quem está com o cadastro, e o conteúdo só se confere sem recusa da situação.
    private static ImpedimentoDoParecerDto[] De(SituacaoParaOParecer situacao, DomainError? cancelada, LeitorDosCadastros leitor,
        CadastroRecebido cadastro, ConteudoDoCadastro conteudo)
    {
        ItensDoCadastro documentos = conteudo.Documentos;
        DocumentosRelidos? lidos = leitor.EstaCom(cadastro.Avaliacao)
            ? new(documentos.Analise, documentos.Lido.ComprovantesDaRevisao, conteudo.EscolhaDaListaId, documentos.EnviadoEm is not null)
            : null;
        DomainError[] doCadastro =
            [.. situacao.Recusas(cadastro.Avaliacao, leitor.DesignacaoId, lidos).Append<DomainError?>(cancelada).OfType<DomainError>()];
        if (doCadastro.Length > 0)
        {
            return [.. doCadastro.Select(static recusa => new ImpedimentoDoParecerDto(recusa.Code, recusa.Message))];
        }

        return DosDocumentosSemAcesso(documentos);
    }

    private static ImpedimentoDoParecerDto[] DosDocumentosSemAcesso(ItensDoCadastro documentos)
    {
        DomainError semAcesso = ParecerDaBancaErrors.ItemSemAcesso();
        IReadOnlyCollection<Guid> fechados = documentos.ItensSemAcesso();
        return [.. documentos.Analise.ADecidir.Where(item => fechados.Contains(item.ItemId))
            .Select(item => new ImpedimentoDoParecerDto(semAcesso.Code, semAcesso.Message, item.ItemId))];
    }
}
