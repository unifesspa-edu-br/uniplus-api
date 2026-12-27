namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O cadastro de assinantes sem banco, com duas pessoas fictícias. As duas começam aptas a assinar pelo CEPS, que conduz a fase do resultado.
/// </summary>
internal sealed class CadastroDeAssinantesDeTeste
{
    internal const string ContaDeBetina = "conta-ficticia-de-betina";
    internal const string ContaDeBreno = "conta-ficticia-de-breno";
    internal const string NomeDeBetina = "Betina Fictícia dos Santos";
    internal const string NomeDeBreno = "Breno Fictício de Souza";

    /// <summary>A lista da fase do resultado.</summary>
    internal static readonly string[] Lista = [ContaDeBetina, ContaDeBreno];

    private readonly IAssinanteReader _assinantes = Substitute.For<IAssinanteReader>();
    private readonly IUnidadeReader _unidades = Substitute.For<IUnidadeReader>();
    private readonly Dictionary<string, AssinanteView> _pessoas = new(StringComparer.Ordinal)
    {
        [ContaDeBetina] = new(ContaDeBetina, NomeDeBetina, UnidadesDeTeste.Ceps.OrigemId, Ativo: true, AceiteVigente: true),
        [ContaDeBreno] = new(ContaDeBreno, NomeDeBreno, UnidadesDeTeste.Ceps.OrigemId, Ativo: true, AceiteVigente: true),
    };

    internal CadastroDeAssinantesDeTeste()
    {
        _assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
        {
            Leituras++;
            AoLer();
            return chamada.ArgAt<IReadOnlyCollection<string>>(0).Where(_pessoas.ContainsKey).Select(codigo => _pessoas[codigo]).ToArray();
        });
        _unidades.ObterPorIdSemCacheAsync(UnidadesDeTeste.Ceps.OrigemId, Arg.Any<CancellationToken>()).Returns(
            new UnidadeView(UnidadesDeTeste.Ceps.OrigemId, "CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", null, "Centro", false, null));
    }

    /// <summary>O que acontece a cada leitura das pessoas.</summary>
    internal Action AoLer { get; set; } = static () => { };

    internal int Leituras { get; private set; }

    internal ConferenciaDosAssinantesDoResultado Conferencia() => new(new LeituraDosAssinantesDaConfiguracao(_assinantes, _unidades));

    internal void Mudar(string conta, Func<AssinanteView, AssinanteView> mudanca) => _pessoas[conta] = mudanca(_pessoas[conta]);

    /// <summary>A pessoa vai para uma unidade que não conduz a fase.</summary>
    internal void Transferir(string conta) => Mudar(conta, static pessoa => pessoa with { UnidadeId = UnidadesDeTeste.Cga.OrigemId });

    /// <summary>As duas pessoas da lista, aptas, como um documento as grava.</summary>
    internal static AssinantesDaEmissao AsDuasAptas() =>
        AssinantesDaEmissao.Criar([new AssinanteApto(1, ContaDeBetina, NomeDeBetina), new AssinanteApto(2, ContaDeBreno, NomeDeBreno)]);

    /// <summary>A primeira pessoa da lista de fora, pela causa dada, e a segunda apta.</summary>
    internal static AssinantesDaEmissao SoBrenoApto(CausaDoAssinantePulado causa = CausaDoAssinantePulado.Inativo) =>
        AssinantesDaEmissao.Criar([new AssinantePulado(1, causa), new AssinanteApto(2, ContaDeBreno, NomeDeBreno)]);
}
