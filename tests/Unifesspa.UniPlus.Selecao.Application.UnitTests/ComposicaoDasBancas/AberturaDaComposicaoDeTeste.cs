namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Monta a abertura da composição sobre os colaboradores do teste.</summary>
internal static class AberturaDaComposicaoDeTeste
{
    /// <summary>Sem <paramref name="leitura"/>, nenhuma configuração está publicada, e só a própria banca é bloqueada.</summary>
    internal static ComposicaoDaBancaSobTrava Montar(IVerificadorDeAcesso acesso, IUnidadeDasBancasNaVersaoVigente fases,
        IComposicaoDaBancaRepository composicoes, ICadastroDaBancaRepository? cadastros = null, LeituraDaDesignacao? leitura = null) =>
        new(acesso, fases, new BloqueioDasBancasParalelas(leitura ?? LeituraSemDados(), composicoes), composicoes,
            cadastros ?? Substitute.For<ICadastroDaBancaRepository>());

    internal static LeituraDaDesignacao LeituraSemDados() => new(Substitute.For<IProcessoSeletivoRepository>(),
        Substitute.For<IRegistroCodecsEnvelope>(), Substitute.For<IInscricaoDoSujeitoNoProcesso>(), Substitute.For<IAtuacoesDaPessoaNasBancas>(),
        Substitute.For<ICadastroDaBancaRepository>());
}
