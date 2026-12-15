namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// O repositório real, que depois de ler o cadastro avisa que leu e só segue quando a outra operação terminou. Assim a
/// operação que espera trabalha com a versão do cadastro que a outra já alterou, como numa corrida de verdade.
/// </summary>
internal sealed class RepositorioQueEsperaOVencedor(
    IRepositorioDosAssinantes interno, TaskCompletionSource leu, Task vencedorConcluiu) : IRepositorioDosAssinantes
{
    public async Task<PessoaCadastradaParaAssinar?> ObterPorIdNaUnidadeAsync(Guid id, Guid unidadeId, CancellationToken cancellationToken) =>
        await EsperarAposLerAsync(await interno.ObterPorIdNaUnidadeAsync(id, unidadeId, cancellationToken));

    public async Task<PessoaCadastradaParaAssinar?> ObterPorReferenciaDoConviteECpfAsync(Guid referenciaDoConvite, Cpf cpf, CancellationToken cancellationToken) =>
        await EsperarAposLerAsync(await interno.ObterPorReferenciaDoConviteECpfAsync(referenciaDoConvite, cpf, cancellationToken));

    public Task<bool> ExisteCpfAsync(Cpf cpf, CancellationToken cancellationToken) => interno.ExisteCpfAsync(cpf, cancellationToken);

    public Task AdicionarAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken) => interno.AdicionarAsync(pessoa, cancellationToken);

    public Task AtualizarAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken) => interno.AtualizarAsync(pessoa, cancellationToken);

    public void Remover(PessoaCadastradaParaAssinar pessoa) => interno.Remover(pessoa);

    public Task<IReadOnlyList<PessoaCadastradaParaAssinar>> ListarDaUnidadeAsync(Guid unidadeId, CancellationToken cancellationToken) =>
        interno.ListarDaUnidadeAsync(unidadeId, cancellationToken);

    private async Task<PessoaCadastradaParaAssinar?> EsperarAposLerAsync(PessoaCadastradaParaAssinar? pessoa)
    {
        leu.TrySetResult();
        await vencedorConcluiu.WaitAsync(TimeSpan.FromSeconds(60));
        return pessoa;
    }
}
