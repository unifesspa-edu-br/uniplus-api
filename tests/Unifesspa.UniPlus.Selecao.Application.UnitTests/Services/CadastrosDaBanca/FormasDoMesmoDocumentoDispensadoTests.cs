namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;

/// <summary>A lista de dispensados quando o mesmo tipo de documento é exigido de formas diferentes.</summary>
public sealed class FormasDoMesmoDocumentoDispensadoTests
{
    private const string NomeSocial = ConjuntoBasicoDaInscricao.DesejaNomeSocial;
    private const string Modalidade = BancasDaChamadaDeTeste.ModalidadeDaConvocacao;

    private readonly CenarioDosDocumentosDoCadastro _cenario = new();
    private readonly Guid _tipo = Guid.CreateVersion7();

    public FormasDoMesmoDocumentoDispensadoTests() =>
        _cenario.Processo.Responder(Escola, "PRIVADA").ComNomes("Nome de teste", "Nome social de teste", desejaNomeSocial: false);

    [Theory(DisplayName = "O documento pedido numa das formas, obrigatória ou facultativa, não entra na lista")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PedidoNumaForma_ForaDaLista(bool pedidaEhObrigatoria)
    {
        (await ListarAsync(
            Forma(pedidaEhObrigatoria, null, (0, Escola, "PRIVADA")),
            Forma(!pedidaEhObrigatoria, null, (0, Escola, "PUBLICA")))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem nenhuma forma pedida, o documento aparece uma vez, só com a resposta que afastou todas")]
    public async Task NenhumaPedida_SoARespostaComum()
    {
        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Forma(obrigatoria: true, null, (0, NomeSocial, true)),
            Forma(obrigatoria: false, null, (0, NomeSocial, true), (0, Escola, "PUBLICA"))))!;

        Resumo(linhas).Should().Equal((NomeSocial, 1, false));
    }

    [Fact(DisplayName = "A obrigatória excluída só pela modalidade não deixa a resposta da facultativa aparecer")]
    public async Task ObrigatoriaPorOutroMotivo_ForaDaLista()
    {
        (await ListarAsync(
            Forma(obrigatoria: true, null, (0, Modalidade, "LI_PPI")),
            Forma(obrigatoria: false, null, (0, Escola, "PUBLICA")))).Should().BeEmpty();
    }

    [Fact(DisplayName = "A facultativa excluída só pela modalidade não impede a resposta que afastou a obrigatória")]
    public async Task FacultativaPorOutroMotivo_ValeAObrigatoria()
    {
        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Forma(obrigatoria: true, null, (0, Escola, "PUBLICA")),
            Forma(obrigatoria: false, null, (0, Modalidade, "LI_PPI"))))!;

        Resumo(linhas).Should().Equal((Escola, 1, false));
    }

    [Theory(DisplayName = "Sem resposta comum, contam as obrigatórias; sem obrigatória ou com duas delas, as respostas juntas")]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, true, true)]
    public async Task SemRespostaComum(bool primeiraObrigatoria, bool segundaObrigatoria, bool porEscola, bool porNome)
    {
        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Forma(primeiraObrigatoria, null, (0, Escola, "PUBLICA")),
            Forma(segundaObrigatoria, null, (0, NomeSocial, true))))!;

        Resumo(linhas).Should().BeEquivalentTo(new[] { (Dado: Escola, Aparece: porEscola), (Dado: NomeSocial, Aparece: porNome) }
            .Where(static esperada => esperada.Aparece).Select(esperada => (esperada.Dado, 1, porEscola && porNome)));
    }

    [Fact(DisplayName = "A resposta comum que sozinha não dispensa uma das formas não basta: aparecem todas")]
    public async Task ComumQueNaoBasta_Todas()
    {
        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Forma(obrigatoria: true, null, (0, Escola, "PUBLICA"), (1, NomeSocial, true)),
            Forma(obrigatoria: true, null, (0, Escola, "PUBLICA"))))!;

        Resumo(linhas).Should().BeEquivalentTo(new[] { (Escola, 1, true), (NomeSocial, 1, true) });
    }

    [Fact(DisplayName = "Entre várias obrigatórias, vale a resposta que todas têm em comum, ainda que a facultativa saia por outra")]
    public async Task ComumAsObrigatorias()
    {
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01").ComContaNoFgts(false);

        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Forma(obrigatoria: true, Familia, (0, ContaNoFgtsDoMembro, true), (0, CandidatoComoMembro.DadoParentesco, "IRMAO")),
            Forma(obrigatoria: true, Familia, (0, ContaNoFgtsDoMembro, true)),
            Forma(obrigatoria: false, Familia, (0, NomeSocial, true))))!;

        Resumo(linhas).Should().Equal((ContaNoFgtsDoMembro, 1, false));
    }

    [Fact(DisplayName = "A exigência que usa o arquivo de outra continua na lista, ainda que o mesmo tipo seja pedido")]
    public async Task UsaOArquivoDeOutra_ContinuaNaLista()
    {
        DocumentoExigido geral = Exigencia().Criar().Value!;
        DocumentoExigido dependente = Exigencia((0, Escola, "PUBLICA")).ComOArquivoDe(geral).Criar().Value!;
        DocumentoExigido outroDependente = Exigencia((0, Escola, "PRIVADA")).ComOArquivoDe(geral).Criar().Value!;

        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Regra(geral, null), Regra(dependente, null), Regra(outroDependente, null)))!;

        Resumo(linhas).Should().Equal((Escola, 1, false));
    }

    [Fact(DisplayName = "No grupo, a conferência é de cada pessoa: só aparece quem não recebeu nenhuma forma")]
    public async Task PorPessoa_SoQuemNaoRecebeuForma()
    {
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01").ComContaNoFgts(true)
            .ComMembro("m-2", "IRMAO", "1990-01-01").ComContaNoFgts(false)
            .ComMembro("m-3", "MAE", "1970-01-01").ComContaNoFgts(false);

        RespostaQueDispensouDto linha = (await ListarAsync(
            Forma(obrigatoria: true, Familia, (0, ContaNoFgtsDoMembro, true)),
            Forma(obrigatoria: false, Familia, (0, CandidatoComoMembro.DadoParentesco, "IRMAO"))))
            .Should().ContainSingle().Subject;

        (linha.Pessoa!.OcorrenciaId, linha.Resposta.DadoCodigo).Should().Be(("m-3", ContaNoFgtsDoMembro));
    }

    [Theory(DisplayName = "A linha só é do grupo inteiro quando a resposta da candidata basta para todas as formas")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GrupoInteiro(bool asDuasDependemSoDaCandidata)
    {
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01").ComContaNoFgts(false).ComMembro("m-2", "IRMAO", "1990-01-01").ComContaNoFgts(false);
        (int, string, object)[] daCandidata = [(0, NomeSocial, true), (0, ContaNoFgtsDoMembro, true)];
        (int, string, object)[] daPessoa = [(0, ContaNoFgtsDoMembro, true)];

        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Forma(obrigatoria: true, Familia, daCandidata),
            Forma(obrigatoria: false, Familia, asDuasDependemSoDaCandidata ? daCandidata : daPessoa)))!;

        linhas.Should().ContainSingle().Which.Documentos.Should().HaveCount(asDuasDependemSoDaCandidata ? 1 : 2).And.OnlyContain(documento =>
            (documento.GrupoRotulo != null) == asDuasDependemSoDaCandidata && (documento.Pessoa == null) == asDuasDependemSoDaCandidata);
    }

    [Theory(DisplayName = "O documento que a pessoa candidata tem fora do grupo e como membro dele é um só")]
    [InlineData("PRIVADA", false, "IRMAO", "parentesco m-1: do grupo")]
    [InlineData("PUBLICA", false, CandidatoComoMembro.ProprioCandidato, "parentesco m-1: do grupo")]
    [InlineData("PUBLICA", false, "IRMAO", "escola: de fora; parentesco m-1: do grupo")]
    [InlineData("PRIVADA", true, "IRMAO", "parentesco m-1: do grupo")]
    [InlineData("PUBLICA", true, "IRMAO", "parentesco m-1: do grupo")]
    [InlineData(null, false, "IRMAO", "parentesco m-0: do grupo; parentesco m-1: do grupo")]
    public async Task CandidataTambemNoGrupo(string? escolaDeFora, bool foraSoParaConferir, string parentescoNoGrupo, string esperadas)
    {
        _cenario.Processo.ComMembroCandidato("m-0").ComMembro("m-1", "MAE", "1980-01-01");
        RegraDeComprovacao noGrupo = Regra(Exigencia((0, CandidatoComoMembro.DadoParentesco, parentescoNoGrupo))
            .ComTipo("DOCUMENTO", "do grupo", "OUTROS").Criar().Value!, Familia);
        EtapaProcesso preAnalise = BancasDaChamadaDeTeste.Etapa(2, null);
        EtapasComPreAnaliseDeTeste.LigarAPreAnalise(_cenario.Etapa, preAnalise);
        DocumentoExigidoDeTeste fora = Exigencia((0, Escola, escolaDeFora ?? "PUBLICA")).ComTipo("DOCUMENTO", "de fora", "OUTROS");
        RegraDeComprovacao[] regras = escolaDeFora is null
            ? [noGrupo]
            : [Regra((foraSoParaConferir ? fora.NaEtapa(preAnalise.Id) : fora).Criar().Value!, null), noGrupo];

        ItensDoCadastro obtido = await _cenario.ListarItensAsync(
            await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa, preAnalise], regras)));

        Descrever(obtido.RespostasQueDispensaram!).Should().Be(esperadas);
    }

    private static string Descrever(IReadOnlyList<RespostaQueDispensouDto> linhas) =>
        string.Join("; ", linhas.Select(static linha => (linha.Pessoa is { } pessoa
                ? $"{(linha.Resposta.DadoCodigo == CandidatoComoMembro.DadoParentesco ? "parentesco" : linha.Resposta.DadoCodigo)} {pessoa.OcorrenciaId}"
                : linha.Resposta.DadoCodigo == Escola ? "escola" : linha.Resposta.DadoCodigo)
            + $": {string.Join(", ", linha.Documentos.Select(static documento => documento.Exigencia.Nome))}").Order(StringComparer.Ordinal));

    private static IEnumerable<(string, int, bool)> Resumo(IReadOnlyList<RespostaQueDispensouDto> linhas) =>
        linhas.Select(static linha =>
            (linha.Resposta.DadoCodigo, linha.Documentos.Count, linha.Documentos.Any(static documento => documento.OutraRespostaTambemDispensou)));

    private DocumentoExigidoDeTeste Exigencia(params (int Clausula, string Dado, object Valor)[] condicoes)
    {
        DocumentoExigidoDeTeste exigencia = DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id).ComTipoDeOrigem(_tipo)
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Sensivel));
        return condicoes.Length == 0 ? exigencia : exigencia.Condicional([.. condicoes.Select(static c => CondicaoGatilho.Criar(
            c.Clausula, c.Dado, Operador.Igual, JsonSerializer.SerializeToElement(c.Valor)).Value!)]);
    }

    private RegraDeComprovacao Forma(bool obrigatoria, string? grupo, params (int Clausula, string Dado, object Valor)[] condicoes) =>
        Regra(Exigencia(condicoes).ComObrigatorio(obrigatoria).Criar().Value!, grupo);

    private static RegraDeComprovacao Regra(DocumentoExigido exigencia, string? grupo) =>
        RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0, grupoDoFormularioParaRepeticao: grupo).Value!;

    private async Task<IReadOnlyList<RespostaQueDispensouDto>?> ListarAsync(params RegraDeComprovacao[] regras) =>
        (await _cenario.ListarItensAsync(await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], regras))))
            .RespostasQueDispensaram;
}
