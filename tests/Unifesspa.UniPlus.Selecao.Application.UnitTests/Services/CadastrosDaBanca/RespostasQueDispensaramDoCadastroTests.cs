namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;

/// <summary>No cadastro aberto, cada resposta que dispensou documento, com os documentos dela e de quem são.</summary>
public sealed class RespostasQueDispensaramDoCadastroTests
{
    private const string NomeSocial = ConjuntoBasicoDaInscricao.DesejaNomeSocial;

    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "O Não de uma pessoa aparece na linha dela, com o documento que deixou de ser pedido e sem o CPF")]
    public async Task RespostaDoFamiliar_NaLinhaDele()
    {
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01").ComContaNoFgts(true)
            .ComMembro("m-2", "IRMAO", "1990-01-01").ComContaNoFgts(false);

        RespostaQueDispensouDto linha = (await ListarAsync(Documento(Familia, (0, ContaNoFgtsDoMembro, true)))).Should().ContainSingle().Subject;

        (linha.Pessoa!.OcorrenciaId, linha.Pessoa.Cpf).Should().Be(("m-2", null));
        (linha.Resposta.DadoCodigo, linha.Resposta.SemAcesso, linha.Resposta.Valor!.Value.GetBoolean()).Should()
            .Be((ContaNoFgtsDoMembro, false, false));
        DocumentoDispensadoDto documento = linha.Documentos.Should().ContainSingle().Subject;
        (documento.OutraRespostaTambemDispensou, documento.GrupoRotulo, documento.Pessoa).Should().Be((false, null, null));
    }

    [Fact(DisplayName = "A resposta da candidata que basta para toda a família vira uma linha só, com o nome do grupo")]
    public async Task RespostaDaCandidata_UmaLinhaParaOGrupo()
    {
        _cenario.Processo.ComNomes("Nome de teste", "Nome social de teste", desejaNomeSocial: false)
            .ComMembro("m-1", "MAE", "1980-01-01").ComContaNoFgts(false).ComMembro("m-2", "IRMAO", "1990-01-01").ComContaNoFgts(true);

        RespostaQueDispensouDto linha = (await ListarAsync(Documento(Familia, (0, NomeSocial, true), (0, ContaNoFgtsDoMembro, true))))
            .Should().ContainSingle().Subject;

        (linha.Pessoa, linha.Resposta.DadoCodigo).Should().Be((null, NomeSocial));
        DocumentoDispensadoDto documento = linha.Documentos.Should().ContainSingle().Subject;
        documento.GrupoRotulo.Should().NotBeNullOrEmpty();
        documento.Pessoa.Should().BeNull();
    }

    [Fact(DisplayName = "O documento que duas respostas dispensaram aparece nas duas linhas, avisando que outra também o dispensou")]
    public async Task DuasRespostas_NasDuasLinhas()
    {
        _cenario.Processo.ComNomes("Nome de teste", "Nome social de teste", desejaNomeSocial: false)
            .ComMembro("m-1", "MAE", "1980-01-01").ComContaNoFgts(false);
        // A candidata não dispensa sozinha: há uma segunda cláusula que depende só da pessoa.
        RegraDeComprovacao regra = Documento(Familia, (0, NomeSocial, true), (0, ContaNoFgtsDoMembro, true), (1, ContaNoFgtsDoMembro, true));

        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(regra))!;

        linhas.Select(static linha => (linha.Pessoa?.OcorrenciaId, linha.Resposta.DadoCodigo)).Should()
            .Equal((null, NomeSocial), ("m-1", ContaNoFgtsDoMembro));
        linhas.SelectMany(static linha => linha.Documentos).Should().HaveCount(2).And
            .OnlyContain(static documento => documento.OutraRespostaTambemDispensou);
        linhas[0].Documentos[0].Pessoa!.OcorrenciaId.Should().Be("m-1");
    }

    [Fact(DisplayName = "Sim ou não vem antes das demais respostas; em cada parte, a candidata e depois a família na ordem informada")]
    public async Task Ordem_SimOuNaoPrimeiro()
    {
        _cenario.Processo.Responder(Escola, "PRIVADA").ComNomes("Nome de teste", "Nome social de teste", desejaNomeSocial: false)
            .ComMembro("m-2", "IRMAO", "1990-01-01").ComContaNoFgts(false).ComMembro("m-1", "MAE", "1980-01-01").ComContaNoFgts(false);

        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(
            Documento(null, (0, Escola, "PUBLICA")),
            Documento(Familia, (0, CandidatoComoMembro.DadoParentesco, "MAE")),
            Documento(Familia, (0, ContaNoFgtsDoMembro, true)),
            Documento(null, (0, NomeSocial, true))))!;

        linhas.Select(static linha => (linha.Pessoa?.OcorrenciaId, linha.Resposta.DadoCodigo)).Should().Equal(
            (null, NomeSocial), ("m-2", ContaNoFgtsDoMembro), ("m-1", ContaNoFgtsDoMembro),
            (null, Escola), ("m-2", CandidatoComoMembro.DadoParentesco));
    }

    [Fact(DisplayName = "A pessoa candidata informada como membro vem antes da família, ainda que informada depois")]
    public async Task Ordem_CandidataComoMembro()
    {
        _cenario.Processo.FamiliaIncluiCandidato = true;
        _cenario.Processo.ComMembro("m-2", "IRMAO", "1990-01-01").ComContaNoFgts(false)
            .ComMembro("eu", CandidatoComoMembro.ProprioCandidato, "2008-01-01").ComContaNoFgts(false);

        IReadOnlyList<RespostaQueDispensouDto> linhas = (await ListarAsync(Documento(Familia, (0, ContaNoFgtsDoMembro, true))))!;

        linhas.Select(static linha => linha.Pessoa!.OcorrenciaId).Should().Equal("eu", "m-2");
    }

    [Fact(DisplayName = "O que não é pedido só pela modalidade não aparece, e a lista vem vazia")]
    public async Task SoPelaModalidade_NaoAparece()
    {
        _cenario.Processo.Responder(Escola, "PRIVADA");

        (await ListarAsync(Documento(null, (0, BancasDaChamadaDeTeste.ModalidadeDaConvocacao, "LI_PPI"), (0, Escola, "PUBLICA"))))
            .Should().BeEmpty();
    }

    [Theory(DisplayName = "A lista não vem nas bancas que não veem a família")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task OutrasBancas_SemALista(TipoDeBanca tipo)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: tipo);
        cenario.Processo.Responder(Escola, "PRIVADA");
        RegraDeComprovacao regra = Documento(cenario.Etapa.Id, null, ordem: 0, (0, Escola, "PUBLICA"));

        CadastroALer cadastro = await cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regra));

        (await cenario.ListarItensAsync(cadastro)).RespostasQueDispensaram.Should().BeNull();
    }

    [Fact(DisplayName = "Quem não pode ver o dado recebe a pergunta, sem o que foi respondido")]
    public async Task SemAcesso_SemOValor()
    {
        _cenario.Processo.Responder(Escola, "PRIVADA");
        CadastroALer cadastro = await ConvocarAsync(Documento(null, (0, Escola, "PUBLICA")));
        ItensDoCadastro itens = await _cenario.ListarItensAsync(cadastro);
        ConfiguracaoVigente vigente = cadastro.Cadastro.Versao;
        DadosDaVersao versao = DadosDaVersao.DosFormularios(vigente.Lida, [.. vigente.Configuracao.Coleta.Formularios]);

        RespostaQueDispensouDto linha = RespostasQueDispensaramDoCadastro.Montar(vigente, versao,
            itens.Lido with { DadosLidos = itens.Lido.DadosLidos with { Permissoes = DecisoesDaProjecao.Vazia } })!.Single();

        (linha.Resposta.DadoCodigo, linha.Resposta.SemAcesso, linha.Resposta.Valor).Should().Be((Escola, true, null));
        JsonSerializer.Serialize(linha, JsonSerializerOptions.Web).Should().NotContain("PRIVADA");
    }

    private RegraDeComprovacao Documento(string? grupo, params (int Clausula, string Dado, object Valor)[] condicoes) =>
        Documento(_cenario.Etapa.Id, grupo, ordem: 0, condicoes);

    private static RegraDeComprovacao Documento(
        Guid etapaId, string? grupo, int ordem, params (int Clausula, string Dado, object Valor)[] condicoes) =>
        RegraDeComprovacao.CriarRegraDeDocumento(DocumentoExigidoDeTeste.Novo().NaEtapa(etapaId)
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Sensivel))
            .Condicional([.. condicoes.Select(static c => CondicaoGatilho.Criar(
                c.Clausula, c.Dado, Operador.Igual, JsonSerializer.SerializeToElement(c.Valor)).Value!)])
            .Criar().Value!, ordem, grupoDoFormularioParaRepeticao: grupo).Value!;

    private Task<CadastroALer> ConvocarAsync(params RegraDeComprovacao[] regras) =>
        _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], regras));

    private async Task<IReadOnlyList<RespostaQueDispensouDto>?> ListarAsync(params RegraDeComprovacao[] regras) =>
        (await _cenario.ListarItensAsync(await ConvocarAsync(regras))).RespostasQueDispensaram;
}
