namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Collections;
using System.Diagnostics.CodeAnalysis;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class PercursoDasDerivacoesDoModeloTests
{
    [Fact]
    public async Task Escolher_MaioridadeDoMembro_ChegaAIdadeEADataDeNascimento()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Catalogo.Add(Atributo(cenario, "MAIOR_IDADE_MEMBRO_FAMILIA"));
        cenario.Catalogo.Add(Atributo(cenario, "IDADE_MEMBRO_FAMILIA"));
        cenario.Catalogo.Add(Declarado("DATA_NASCIMENTO_MEMBRO_FAMILIA"));
        CatalogoConsultado catalogo = new(cenario);
        DerivacoesEscolhidas resultado = await Escolher(cenario, catalogo, "MAIOR_IDADE_MEMBRO_FAMILIA");
        resultado.Recusas.Should().BeEmpty();
        catalogo.Consultas.Should().Equal("MAIOR_IDADE_MEMBRO_FAMILIA", "IDADE_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA");
    }

    [Fact]
    public async Task Aplicar_RegraPadraoCitaOutroDadoDerivado_CopiaAsDuasRegras()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        RegrasPadrao(cenario, new()
        {
            ["FLAG"] = [RegraDerivacao.CriarBooleana(Quando("FLAG_SEM_REGRA", true))],
            ["FLAG_SEM_REGRA"] = [RegraDerivacao.CriarBooleana(Quando("QUILOMBOLA", true))]
        });
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 1), "FLAG", "IGUAL", true);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0), item]));
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(e => e.Error.Message)));
        resultado.Value!.DerivacoesCopiadas.Should().BeEquivalentTo("FLAG", "FLAG_SEM_REGRA");
        cenario.Processo.RegrasDerivacao.Select(r => r.CodigoDado).Should().BeEquivalentTo("FLAG", "FLAG_SEM_REGRA");
    }

    [Fact]
    public async Task Aplicar_RegraPadraoCitaDadoInformado_ChegaAoDadoEAplicaSemRecusa()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        CatalogoConsultado catalogo = new(cenario);
        DerivacoesEscolhidas escolha = await Escolher(cenario, catalogo, "FLAG");
        escolha.Recusas.Should().BeEmpty();
        catalogo.Consultas.Should().Equal("FLAG", "QUILOMBOLA");
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 1), "FLAG", "IGUAL", true);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0), item]));
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(e => e.Error.Message)));
        resultado.Value!.DerivacoesCopiadas.Should().Equal("FLAG");
    }

    private static DadoCandidatoView Atributo(CenarioDaAplicacaoDoModeloDeFormulario cenario, string codigo) =>
        cenario.Catalogo.Single(d => d.Codigo == "FAIXA_ETARIA") with { Codigo = codigo, Nome = codigo, Binding = $"ATRIBUTO_CANDIDATO:{codigo}" };

    private static void RegrasPadrao(CenarioDaAplicacaoDoModeloDeFormulario cenario, Dictionary<string, IReadOnlyList<RegraDerivacao>> regras) =>
        cenario.Dados.ListarRegrasPadraoAsync(Arg.Any<CancellationToken>()).Returns(regras);

    private static Task<DerivacoesEscolhidas> Escolher(CenarioDaAplicacaoDoModeloDeFormulario cenario, CatalogoConsultado catalogo, string citado)
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(cenario.Processo, cenario.Catalogo) with { Dados = catalogo };
        SelecaoDasDerivacoesDoModelo selecao = new(cenario.Processo, contexto, cenario.Dados, new RelatorioDaAplicacaoDoModelo());
        return selecao.EscolherAsync([citado], CancellationToken.None);
    }

    private sealed class CatalogoConsultado(CenarioDaAplicacaoDoModeloDeFormulario cenario) : IReadOnlyDictionary<string, DadoCandidatoView>
    {
        private readonly Dictionary<string, DadoCandidatoView> _dados = cenario.Catalogo.ToDictionary(d => d.Codigo, StringComparer.Ordinal);
        public List<string> Consultas { get; } = [];
        public DadoCandidatoView this[string key] => _dados[key];
        public IEnumerable<string> Keys => _dados.Keys;
        public IEnumerable<DadoCandidatoView> Values => _dados.Values;
        public int Count => _dados.Count;
        public bool ContainsKey(string key) => _dados.ContainsKey(key);
        public IEnumerator<KeyValuePair<string, DadoCandidatoView>> GetEnumerator() => _dados.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public bool TryGetValue(string key, [MaybeNullWhen(false)] out DadoCandidatoView value)
        {
            Consultas.Add(key);
            return _dados.TryGetValue(key, out value);
        }
    }
}
