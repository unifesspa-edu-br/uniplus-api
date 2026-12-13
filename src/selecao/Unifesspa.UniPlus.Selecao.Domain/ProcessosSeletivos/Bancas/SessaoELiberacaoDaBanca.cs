namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A sessão como o documento ou o pedido a declara. A ausência do bloco inteiro é a banca sem sessão declarada.</summary>
public sealed record SessaoDeclarada(string? Forma, string? Local = null, string? EnderecoInstitucional = null);

/// <summary>A liberação da declaração de participação como o documento a declara. O marco ainda não é reconhecido.</summary>
public sealed record LiberacaoDeclarada(DateTimeOffset? Data, string? Marco = null);

/// <summary>
/// A sessão e a liberação da declaração de participação já conferidas de uma banca; cada uma é nula quando a banca não a declara.
/// As duas conferências são independentes: as recusas vêm juntas, na ordem da sessão e da liberação.
/// </summary>
public sealed record SessaoELiberacaoDaBanca(SessaoDaBanca? Sessao, LiberacaoDaDeclaracaoDeParticipacao? Liberacao)
{
    public static Result<SessaoELiberacaoDaBanca> Criar(SessaoDeclarada? sessao, LiberacaoDeclarada? liberacao, string banca)
    {
        Result<SessaoDaBanca>? conferida = sessao is null ? null : SessaoDaBanca.Criar(sessao.Forma, sessao.Local, sessao.EnderecoInstitucional, banca);
        Result<LiberacaoDaDeclaracaoDeParticipacao>? liberada = liberacao is null ? null : LiberacaoDaDeclaracaoDeParticipacao.Criar(liberacao.Data, banca, liberacao.Marco);
        FieldError[] erros = [.. conferida?.Errors ?? [], .. liberada?.Errors ?? []];

        return erros.Length > 0
            ? Result<SessaoELiberacaoDaBanca>.ValidationFailure(erros)
            : Result<SessaoELiberacaoDaBanca>.Success(new(conferida?.Value, liberada?.Value));
    }
}
