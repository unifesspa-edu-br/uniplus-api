namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Acha o cadastro a que o convite se refere. A referência e o CPF da conta casam na mesma busca; o cadastro precisa estar
/// ativo com o aceite pendente e, se já houver conta vinculada, ser a da pessoa autenticada. Qualquer outra situação
/// devolve o mesmo nulo, para a resposta não revelar qual condição falhou.
/// </summary>
internal static class LocalizacaoDoConviteDeAssinante
{
    public static async Task<PessoaCadastradaParaAssinar?> LocalizarAsync(
        IRepositorioDosAssinantes repositorio, Guid referencia, string? cpfDaConta, string? emissor, string? codigoDaConta,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        Result<Cpf> cpf = Cpf.Criar(cpfDaConta);
        if (cpf.IsFailure || string.IsNullOrWhiteSpace(emissor) || string.IsNullOrWhiteSpace(codigoDaConta))
        {
            return null;
        }

        PessoaCadastradaParaAssinar? pessoa = await repositorio.ObterPorReferenciaDoConviteECpfAsync(referencia, cpf.Value!, cancellationToken).ConfigureAwait(false);
        return pessoa is { AceitePendente: true } && ContaPermitida(pessoa, emissor, codigoDaConta) ? pessoa : null;
    }

    private static bool ContaPermitida(PessoaCadastradaParaAssinar pessoa, string emissor, string codigoDaConta) =>
        !pessoa.Aceite.ContaVinculada || pessoa.Aceite.VinculadoA(emissor, codigoDaConta);
}
