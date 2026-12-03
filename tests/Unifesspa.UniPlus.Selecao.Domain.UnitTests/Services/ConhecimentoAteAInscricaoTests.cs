namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConhecimentoAteAInscricaoTests
{
    private const string Nascimento = "DATA_NASCIMENTO_MEMBRO_FAMILIA";
    private const string Idade = "IDADE_MEMBRO_FAMILIA";
    private const string Maioridade = "MAIOR_IDADE_MEMBRO_FAMILIA";

    [Theory]
    [InlineData(Maioridade, true, true)]
    [InlineData(Maioridade, false, false)]
    [InlineData(Idade, true, true)]
    [InlineData(Idade, false, false)]
    public void ConheceODado_DerivadoDoSistema_ConsideraARaizProduzida(string dado, bool produzNascimento, bool esperado) =>
        Conhecimento(produzNascimento).ConheceODado(dado).Should().Be(esperado);

    [Fact]
    public void ConheceODado_DependenteDeDadoConhecidoDeFora_EConhecido()
    {
        Dictionary<string, DadoResolvido> conhecidos = new() { [Idade] = DadoResolvido.NaoInformado() };
        Conhecimento(false, conhecidos).ConheceODado(Maioridade).Should().BeTrue();
    }

    [Fact]
    public void DependenciasDoSistema_TabelaDeDerivados_NaoTemCiclo() =>
        DerivadosDoSistema.Dependencias.Keys.Should().OnlyContain(dado => !TemCiclo(dado, new HashSet<string>(StringComparer.Ordinal)));

    private static bool TemCiclo(string dado, HashSet<string> caminho)
    {
        if (!caminho.Add(dado))
        {
            return true;
        }

        bool ciclo = DerivadosDoSistema.Dependencias.TryGetValue(dado, out IReadOnlyList<string>? dependencias)
            && dependencias.Any(d => TemCiclo(d, caminho));
        caminho.Remove(dado);
        return ciclo;
    }

    private static ConhecimentoAteAInscricao Conhecimento(bool produzNascimento, IReadOnlyDictionary<string, DadoResolvido>? conhecidos = null)
    {
        CodigoDoFormulario codigo = FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao);
        DefinicaoItem[] itens = produzNascimento ? [new(Nascimento, null, Obrigatoriedade.Sempre, [])] : [];
        DefinicaoFormulario definicao = new([new(DefinicaoDoProcesso.CodigoDaPagina(codigo, "DADOS"), null, itens)], [], []);
        ConfiguracaoAvaliavel configuracao = ApoioDaAvaliacaoDosDocumentos.ComRegrasSemGrupo([]) with { Definicao = definicao };
        return ConhecimentoAteAInscricao.De(configuracao, [codigo], conhecidos ?? new Dictionary<string, DadoResolvido>());
    }
}
