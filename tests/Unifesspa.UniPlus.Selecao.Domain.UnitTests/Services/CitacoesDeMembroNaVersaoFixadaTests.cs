namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ReservaDeVagasDeTeste;

/// <summary>As citações da pessoa candidata e de cada membro sobre a inscrição enviada com duas opções de curso e família.</summary>
public sealed class CitacoesDeMembroNaVersaoFixadaTests
{
    private const string Familia = "FAMILIA_INSCRICAO";
    private const string DaSegundaOpcao = "MODALIDADE_SEGUNDA_OPCAO";
    private const string DaFamilia = "PROPRIEDADE_NA_FAMILIA";

    private static readonly string[] Textos = [DaSegundaOpcao, DaFamilia];

    [Fact(DisplayName = "Sem membro nem grupo repetido, o pedido por textos e o por citações leem e resolvem o mesmo")]
    public void SemMembroNemGrupo_TextosECitacoesEquivalem()
    {
        ContextoDaVersaoFixada contexto = ContextoComFamiliaESegundaOpcao();
        PedidoDeDadosDasInscricoes porTextos = new(Guid.CreateVersion7(), 1, Textos, []);

        DadosCitadosNaVersaoFixada dosTextos = new(contexto, porTextos.Citacoes(contexto.Configuracao.Definicao));
        DadosCitadosNaVersaoFixada dasCitacoes = new(contexto, new(Textos, [], []));

        dasCitacoes.Pedidas.Should().BeEquivalentTo(dosTextos.Pedidas);
        dasCitacoes.CalculaDadoDeData.Should().Be(dosTextos.CalculaDadoDeData);
        EmTexto(Resolver(dasCitacoes)).Should().BeEquivalentTo(EmTexto(Resolver(dosTextos)));
    }

    [Fact(DisplayName = "O agregado da família e a modalidade da 2ª opção pedem o subitem somado e as perguntas da cota")]
    public void AgregadoESegundaOpcao_PedemOSubitemEAsPerguntas()
    {
        RespostasPedidas pedidas = new DadosCitadosNaVersaoFixada(ContextoComFamiliaESegundaOpcao(), new(Textos, [], [])).Pedidas;

        pedidas.SubitensPorGrupo.Keys.Should().Equal(Familia);
        pedidas.SubitensPorGrupo[Familia].Should().BeEquivalentTo(["PROPRIEDADE_RURAL"]);
        pedidas.Dados.Should().Contain("CONCORRER_PPI");
    }

    [Fact(DisplayName = "O dado de membro citado é lido e não vira dado da pessoa; o dado citado duas vezes tem uma entrada só")]
    public void DadoDeMembro_LidoSemVirarDadoDaPessoa()
    {
        DadosCitadosNaVersaoFixada citados = new(ContextoComFamiliaESegundaOpcao(),
            new([.. Textos, DaFamilia], [(Familia, "NOME_MEMBRO_FAMILIA")], [Familia]));

        citados.Pedidas.SubitensPorGrupo[Familia].Should().BeEquivalentTo(["PROPRIEDADE_RURAL", "NOME_MEMBRO_FAMILIA"]);
        Resolver(citados).Dados.Keys.Should().BeEquivalentTo(Textos);
    }

    private static Dictionary<string, string?> EmTexto(DadosResolvidosDaInscricao resolvidos) =>
        resolvidos.Dados.ToDictionary(static dado => dado.Key, static dado => dado.Value.Valor?.GetRawText(), StringComparer.Ordinal);

    private static DadosResolvidosDaInscricao Resolver(DadosCitadosNaVersaoFixada citados) =>
        citados.Resolver(Lida(), envio: null, datas: [], new Dictionary<string, DadoResolvido>());

    private static ContextoDaVersaoFixada ContextoComFamiliaESegundaOpcao()
    {
        ConfiguracaoAvaliavel daOferta = Configuracao(derivaModalidade: true);
        DefinicaoGrupo familia = new(Familia, null, Obrigatoriedade.Sempre, 0, null,
            [new DefinicaoItem("PROPRIEDADE_RURAL", null, Obrigatoriedade.Sempre, []), new DefinicaoItem("NOME_MEMBRO_FAMILIA", null, Obrigatoriedade.Sempre, [])],
            incluiCandidato: false);
        DefinicaoPagina reserva = daOferta.Definicao.Paginas.Single();
        DefinicaoFormulario definicao = new(
            [new DefinicaoPagina(reserva.Codigo, null, reserva.Itens, [familia])], [], daOferta.Definicao.Derivacoes,
            [new DefinicaoAgregado(DaFamilia, Familia, "PROPRIEDADE_RURAL", OperacaoAgregado.Existe)]);
        ConfiguracaoAvaliavel comFamilia = daOferta with { Definicao = definicao };
        RespostasAdmitidas admitidas = new(new Dictionary<string, DefinicaoDaResposta>(), new HashSet<string>(), new Dictionary<string, IReadOnlySet<string>>(),
            new HashSet<Guid>(), new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);
        return new([], new Dictionary<string, IReadOnlySet<string>>(), admitidas, comFamilia, comFamilia, comFamilia, []);
    }

    private static RespostasLidas Lida()
    {
        Dictionary<string, JsonElement> membro = new() { ["PROPRIEDADE_RURAL"] = JsonSerializer.SerializeToElement(true) };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { [Familia] = [new("1", membro)] };
        return new(Guid.CreateVersion7(), 1, FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
                Respostas(OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: true, q: false, renda: true), grupos, []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio));
    }
}
