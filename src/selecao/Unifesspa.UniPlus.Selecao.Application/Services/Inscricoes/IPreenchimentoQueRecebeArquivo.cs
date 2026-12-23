namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.ValueObjects;

/// <summary>O preenchimento que recebe o arquivo de um documento exigido, e o que vale para ele.</summary>
internal interface IPreenchimentoQueRecebeArquivo
{
    Inscricao Inscricao { get; }

    CorrecoesDaInscricao Correcoes { get; }

    /// <summary>O formulário como a pessoa o enviou, de onde parte a correção pendente dele.</summary>
    Task<FormularioDaInscricao> BaseDaCorrecaoAsync(CancellationToken cancellationToken);

    Task<IPermissaoParaAlterarArquivos> PermissaoAsync(CancellationToken cancellationToken);

    /// <summary>O identificador do preenchimento do formulário da exigência, criado quando ainda não existe.</summary>
    Task<Guid> ObterOuCriarAsync(DocumentoExigido exigencia, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken);

    /// <summary>Faz um documento que já existe valer neste preenchimento.</summary>
    Task ReceberNoDocumentoExistenteAsync(ApresentacaoDeDocumento documento, CancellationToken cancellationToken);
}
