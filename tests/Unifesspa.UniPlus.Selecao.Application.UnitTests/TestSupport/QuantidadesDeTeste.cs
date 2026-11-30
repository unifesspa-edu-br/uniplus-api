namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A quantidade de valores dos dados citados nas condições dos testes, sem passar pelo catálogo nem pela versão.</summary>
internal static class QuantidadesDeTeste
{
    /// <summary>Nenhum dado citado: serve ao processo sem condição.</summary>
    internal static QuantidadesDosDadosCitados Nenhuma => new(new Dictionary<string, QuantidadeDeValores>());

    /// <summary>Todos os dados informados com um único valor.</summary>
    internal static QuantidadesDosDadosCitados DeUmValor(params string[] dados) =>
        new(dados.ToDictionary(static d => d, static _ => QuantidadeDeValores.ValorUnico, StringComparer.Ordinal));

    /// <summary>Cada dado com a quantidade informada.</summary>
    internal static QuantidadesDosDadosCitados De(params (string Dado, QuantidadeDeValores Quantidade)[] dados) =>
        new(dados.ToDictionary(static d => d.Dado, static d => d.Quantidade, StringComparer.Ordinal));

    /// <summary>
    /// O leitor do catálogo que responde só os dados pedidos entre os informados, como o leitor real; sem a informação de um
    /// dado pedido, ele fica fora da resposta.
    /// </summary>
    internal static IDadoCandidatoReader LeitorDoCatalogo(params (string Dado, QuantidadeDeValores Quantidade)[] catalogo)
    {
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarQuantidadesPorCodigoAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => Task.FromResult<IReadOnlyDictionary<string, QuantidadeDeValores>>(
                catalogo.Where(c => chamada.Arg<IReadOnlyCollection<string>>().Contains(c.Dado, StringComparer.Ordinal))
                    .ToDictionary(static c => c.Dado, static c => c.Quantidade, StringComparer.Ordinal)));
        return leitor;
    }

    /// <summary>A leitura do processo em rascunho, como o GET a faz, com a quantidade dos dados vinda do catálogo informado.</summary>
    internal static async Task<ProcessoSeletivoDto> LerDoRascunhoAsync(ProcessoSeletivo processo, params (string Dado, QuantidadeDeValores Quantidade)[] catalogo)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return await LerAsync(processo, repositorio, LeitorDoCatalogo(catalogo)).ConfigureAwait(false);
    }

    /// <summary>A leitura do processo pelo repositório informado: sem versão publicada, a quantidade vem do leitor do catálogo.</summary>
    internal static async Task<ProcessoSeletivoDto> LerAsync(ProcessoSeletivo processo, IProcessoSeletivoRepository repositorio, IDadoCandidatoReader leitor)
    {
        Result<ProcessoSeletivoDto> lido = await ObterProcessoSeletivoQueryHandler.Handle(
            new ObterProcessoSeletivoQuery(processo.Id), repositorio, leitor, Substitute.For<IRegistroCodecsEnvelope>(), CancellationToken.None)
            .ConfigureAwait(false);
        return lido.Value!;
    }
}
