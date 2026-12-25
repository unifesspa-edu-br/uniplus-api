namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas do processo e os cadastros delas em memória; anota no roteiro do teste cada operação, na ordem em que acontece.</summary>
internal sealed class CadastrosDasBancasEmMemoria(List<string> roteiro, IEnumerable<IdentidadeDaBanca> declaradas) : ICadastroDaBancaRepository
{
    internal List<IdentidadeDaBanca> Bancas { get; } = [.. declaradas];

    internal List<CadastroDaBanca> Gravados { get; } = [];

    public Task<CadastroDaBanca?> ObterAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        roteiro.Add("lê o cadastro");
        return Task.FromResult(Gravados.SingleOrDefault(cadastro => cadastro.Id == bancaId && cadastro.ProcessoSeletivoId == processoId));
    }

    // Cada mudança aceita avança a revisão, como a versão da linha no banco.
    public RevisaoDoRegistro ObterRevisao(CadastroDaBanca cadastro) => new(cadastro.Alteracoes.Count + (cadastro.EstaEncerrada() ? 1 : 0));

    public Task<IdentidadeDaBanca?> ObterBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken) =>
        Task.FromResult(Bancas.SingleOrDefault(banca => banca.Id == bancaId && banca.ProcessoSeletivoId == processoId && !banca.EstaRetirada()));

    public Task<IReadOnlyDictionary<Guid, CadastroNaRevisao>> ListarParaLeituraAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken)
    {
        roteiro.Add("lê os horários");
        return Task.FromResult<IReadOnlyDictionary<Guid, CadastroNaRevisao>>(Gravados.Where(cadastro => bancas.Contains(cadastro.Id))
            .ToDictionary(static cadastro => cadastro.Id, cadastro => new CadastroNaRevisao(cadastro, ObterRevisao(cadastro))));
    }

    public Task<IReadOnlySet<Guid>> ListarEncerradasAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<Guid>>(Gravados.Where(cadastro => bancas.Contains(cadastro.Id) && cadastro.EstaEncerrada())
            .Select(static cadastro => cadastro.Id).ToHashSet());

    public void Adicionar(IdentidadeDaBanca banca, CadastroDaBanca cadastro)
    {
        Bancas.Add(banca);
        Adicionar(cadastro);
    }

    public void Adicionar(CadastroDaBanca cadastro)
    {
        roteiro.Add("inclui o cadastro");
        Gravados.Add(cadastro);
    }

    internal IReadOnlyList<BancaNoCadastroDaUnidade> NoCadastroDaUnidade() =>
        [.. Gravados.Select(cadastro => new BancaNoCadastroDaUnidade(
            cadastro.Id, Bancas.Single(banca => banca.Id == cadastro.Id).BancaDeOrigemId, cadastro.Nome))];
}
