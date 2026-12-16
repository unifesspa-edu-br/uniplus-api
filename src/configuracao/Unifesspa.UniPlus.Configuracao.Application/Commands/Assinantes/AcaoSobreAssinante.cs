namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A abertura comum das ações da gestão sobre um cadastro existente: a versão esperada informada, o cadastro da
/// unidade da rota e a versão conferida, nesta ordem. A permissão na unidade já foi decidida antes de chegar aqui.
/// </summary>
internal static class AcaoSobreAssinante
{
    public static async Task<Result<PessoaCadastradaParaAssinar>> AbrirAsync(
        IRepositorioDosAssinantes repositorio, Guid unidadeId, Guid id, int? versaoEsperada, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        if (versaoEsperada is null)
        {
            return Result<PessoaCadastradaParaAssinar>.Failure(RecusasDoCadastroDeAssinantes.PrecondicaoRequerida);
        }

        PessoaCadastradaParaAssinar? pessoa = await repositorio.ObterPorIdNaUnidadeAsync(id, unidadeId, cancellationToken).ConfigureAwait(false);
        return pessoa switch
        {
            null => Result<PessoaCadastradaParaAssinar>.Failure(RecusasDoCadastroDeAssinantes.NaoEncontrado),
            _ when pessoa.VersaoDoCadastro != versaoEsperada => Result<PessoaCadastradaParaAssinar>.Failure(RecusasDoCadastroDeAssinantes.PrecondicaoFalhou),
            _ => Result<PessoaCadastradaParaAssinar>.Success(pessoa),
        };
    }

    /// <summary>Abre o cadastro e, só se a precondição passar, executa a ação; senão devolve a recusa da abertura.</summary>
    public static async Task<(Result<AssinanteDto>, IEnumerable<object>)> ExecutarAsync(
        IRepositorioDosAssinantes repositorio, Guid unidadeId, Guid id, int? versaoEsperada,
        Func<PessoaCadastradaParaAssinar, Task<(Result<AssinanteDto>, IEnumerable<object>)>> acao, CancellationToken cancellationToken)
    {
        Result<PessoaCadastradaParaAssinar> aberta = await AbrirAsync(repositorio, unidadeId, id, versaoEsperada, cancellationToken).ConfigureAwait(false);
        return aberta.Value is { } pessoa ? await acao(pessoa).ConfigureAwait(false) : Recusada(aberta.Errors);
    }

    public static (Result<AssinanteDto>, IEnumerable<object>) Recusada(IReadOnlyList<FieldError> recusas) =>
        (Result<AssinanteDto>.ValidationFailure(recusas), []);

    /// <summary>
    /// Grava a ação e entrega o aviso, quando houver, na mesma transação. O conflito de gravação propaga: as ações não
    /// levam chave de idempotência (ADR-0119).
    /// </summary>
    public static async Task<(Result<AssinanteDto>, IEnumerable<object>)> ConcluirAsync(
        PessoaCadastradaParaAssinar pessoa, UnidadeView? unidadeDoAviso, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        EnviarEmail? aviso = unidadeDoAviso is null ? null : await convite.PrepararAsync(pessoa, unidadeDoAviso, cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(convite);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await repositorio.AtualizarAsync(pessoa, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<object> mensagens = aviso is null ? [] : await convite.EntregarAsync(aviso, cancellationToken).ConfigureAwait(false);
        return (Result<AssinanteDto>.Success(pessoa.ToDto()), mensagens);
    }
}
