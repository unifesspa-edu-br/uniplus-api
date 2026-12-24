namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;
using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>Os dados que o edital declara que cada documento comprova, ao lado do documento, no cadastro aberto.</summary>
public sealed class DadosComprovadosPeloDocumentoTests
{
    private const string Civil = PersonasDeTeste.NomeFernandaDrumond;
    private const string NomeDaMaeNaFamilia = PersonasDeTeste.NomeKevinCarvalho;
    private const string NomeDoIrmao = "Irmão de Teste";

    private static readonly string CpfDaCandidata = PersonasDeTeste.FernandaDrumond.Valor;
    private static readonly string CpfDaMae = PersonasDeTeste.KevinCarvalho.Valor;
    private static readonly string CpfDoIrmao = PersonasDeTeste.ErickIsaacRamos.Valor;

    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "O laudo traz as respostas que ele comprova na ordem do formulário, e a que não foi dada sai sem valor e com acesso")]
    public async Task Laudo_RespondidoENaoInformado()
    {
        _cenario.Processo.Responder(Deficiencia, "FISICA");

        IReadOnlyList<DadoAnalisadoDto> dados = (await ItemAsync(_cenario, Comprovando(_cenario, null, Cid, Deficiencia))).DadosComprovados!;

        dados.Select(static dado => (dado.DadoCodigo, dado.SemAcesso)).Should().Equal((Deficiencia, false), (Cid, false));
        dados[0].Valor!.Value.GetProperty("codigo").GetString().Should().Be("FISICA");
        dados[1].Valor.Should().BeNull();
    }

    [Fact(DisplayName = "O documento de identidade traz o nome e o RG por extenso e o CPF completo")]
    public async Task Identidade_NomeRgECpf()
    {
        _cenario.Processo.Responder(ConjuntoBasicoDaInscricao.Nome, Civil).Responder(NumeroDoRg, "12.868.927-4").Responder(Cpf, CpfDaCandidata);

        ItemDoCadastroDto item = await ItemAsync(_cenario, Comprovando(_cenario, null, NumeroDoRg, ConjuntoBasicoDaInscricao.Nome, Cpf));

        Textos(item).Should().Equal((Cpf, "699.598.363-71"), (NumeroDoRg, "12.868.927-4"), (ConjuntoBasicoDaInscricao.Nome, Civil));
    }

    [Theory(DisplayName = "O CPF completo da pessoa candidata e o de um familiar aparecem iguais na identificação, no que foi declarado e no que o documento comprova")]
    [InlineData(TipoDeBanca.AnaliseDocumental)]
    [InlineData(TipoDeBanca.PreAnaliseDocumental)]
    public async Task Cpf_IgualEmTodoOCadastro(TipoDeBanca tipo)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: tipo);
        cenario.Processo.Responder(Cpf, CpfDaCandidata);
        CadastroALer cadastro = await ConvocarComFamiliaAsync(cenario, Comprovando(cenario, null, Cpf), Comprovando(cenario, Familia, CpfDoMembro),
            Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Cpf, CpfDaCandidata)),
            PorMembro(Familia, cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (CpfDoMembro, CpfDaMae)));

        ItensDoCadastro obtido = await cenario.ListarItensAsync(cadastro);
        SecaoDeclaradaDto[] declarados = [.. await cenario.ListarDeclaradosAsync(cadastro)];

        ItemDoCadastroDto daMae = obtido.Itens.First(static item => item.Pessoa is { OcorrenciaId: "mae" });
        obtido.Lido.Identificacao.Cpf.Should().Be(CpfDaCandidata);
        new[] { Textos(obtido.Itens[0]).Single().Texto, declarados.SelectMany(static secao => secao.Itens).Single().Valor!.Value.GetString() }
            .Should().AllBe("699.598.363-71");
        daMae.Pessoa!.Cpf.Should().Be(CpfDaMae);
        new[] { Textos(daMae).Single().Texto, CpfDeclaradoDe("mae", declarados) }.Should().AllBe("332.573.503-76");
    }

    private static string? CpfDeclaradoDe(string ocorrenciaId, SecaoDeclaradaDto[] declarados) => declarados.SelectMany(static secao => secao.Grupos)
        .SelectMany(static grupo => grupo.Ocorrencias).Single(pessoa => pessoa.Id == ocorrenciaId).Itens.Single().Valor!.Value.GetString();

    [Fact(DisplayName = "O CPF que não é válido aparece oculto por inteiro")]
    public async Task CpfInvalido_OcultoPorInteiro()
    {
        _cenario.Processo.Responder(Cpf, "111.111.111-11");

        Textos(await ItemAsync(_cenario, Comprovando(_cenario, null, Cpf))).Should().Equal((Cpf, ItensDaInscricao.MascaraTotal));
    }

    [Fact(DisplayName = "O documento de cada familiar traz as respostas dele, e o da própria pessoa candidata no grupo, nenhuma resposta")]
    public async Task Familia_CadaUmComAsPropriasRespostas()
    {
        CadastroALer cadastro = await ConvocarComFamiliaAsync(_cenario, Comprovando(_cenario, Familia, NomeDoMembro, CpfDoMembro));

        IReadOnlyList<ItemDoCadastroDto> itens = (await _cenario.ListarItensAsync(cadastro)).Itens;

        itens.Select(static item => item.Pessoa!.OcorrenciaId).Should().Equal("mae", "eu", "irmao");
        Textos(itens[0]).Should().Equal((NomeDoMembro, NomeDaMaeNaFamilia), (CpfDoMembro, "332.573.503-76"));
        Textos(itens[1]).Should().Equal((NomeDoMembro, null), (CpfDoMembro, null));
        Textos(itens[2]).Should().Equal((NomeDoMembro, NomeDoIrmao), (CpfDoMembro, "334.342.259-27"));
    }

    [Fact(DisplayName = "O documento que se repete por familiar traz a resposta da pessoa candidata quando comprova um dado dela")]
    public async Task Familia_DadoDaPessoaCandidata()
    {
        _cenario.Processo.Responder(NomeDaMae, NomeDaMaeNaFamilia);
        CadastroALer cadastro = await ConvocarComFamiliaAsync(_cenario, Comprovando(_cenario, Familia, NomeDaMae));

        (await _cenario.ListarItensAsync(cadastro)).Itens.Should().HaveCount(3).And
            .OnlyContain(static item => Textos(item).Single().Texto == NomeDaMaeNaFamilia);
    }

    [Fact(DisplayName = "O dado de familiar num documento que não se repete por pessoa sai sem valor")]
    public async Task DadoDeFamiliar_DocumentoSemPessoa()
    {
        CadastroALer cadastro = await ConvocarComFamiliaAsync(_cenario, Comprovando(_cenario, null, NomeDoMembro));

        ItemDoCadastroDto item = (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        Textos(item).Should().Equal((NomeDoMembro, null));
    }

    [Fact(DisplayName = "O dado calculado sai com o valor gravado no envio: o município pelo nome e a idade de cada familiar")]
    public async Task Calculados_ValorGravado()
    {
        _cenario.Processo.ComMunicipioGravado(JsonSerializer.SerializeToElement(new { codigo = "1504208", nome = "Marabá" }));
        _cenario.Processo.ComMembroComIdadeGravada("m-1", "2010-01-01", IdadeDoMembro.Idade, 16, new DateOnly(2026, 12, 1));
        CadastroALer cadastro = await ConvocarAsync(_cenario,
            Comprovando(_cenario, null, MunicipioDeResidencia), Comprovando(_cenario, Familia, IdadeDoMembro.Idade));

        IReadOnlyList<ItemDoCadastroDto> itens = (await _cenario.ListarItensAsync(cadastro)).Itens;

        itens[0].DadosComprovados!.Single().Valor!.Value.GetRawText().Should().Contain("Marab");
        itens[1].DadosComprovados!.Single().Valor!.Value.GetString().Should().Be("16");
    }

    [Fact(DisplayName = "O documento sem dado declarado sai sem a lista")]
    public async Task SemDadoDeclarado_SemALista() =>
        (await ItemAsync(_cenario, Comprovando(_cenario, null))).DadosComprovados.Should().BeNull();

    [Fact(DisplayName = "Enquanto não se sabe se a pessoa passa pela etapa, o documento aparece sem os dados que comprova")]
    public async Task PublicoIndefinido_SemALista()
    {
        CenarioDosDocumentosDoCadastro cenario = new(ExibicaoDeTeste.Quando(RendaDeclarada, Operador.Igual, "BAIXA"));
        cenario.Processo.Responder(Escola, "PUBLICA");

        ItemDoCadastroDto item = await ItemAsync(cenario, Comprovando(cenario, null, Escola));

        (item.Indefinida, item.DadosComprovados).Should().Be((true, null));
    }

    [Theory(DisplayName = "Na heteroidentificação e na biopsicossocial, o documento não traz CPF nem dado de familiar, e traz os demais dados da pessoa candidata")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task OutrasBancas_SemCpfNemFamiliar(TipoDeBanca tipo)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: tipo);
        cenario.Processo.Responder(Deficiencia, "FISICA");
        CadastroALer cadastro = await ConvocarComFamiliaAsync(cenario, Comprovando(cenario, null, Cpf, ConjuntoBasicoDaInscricao.CinNumero, Deficiencia, NomeDoMembro),
            Comprovando(cenario, null, Cpf), Comprovando(cenario, Familia, NomeDoMembro, CpfDoMembro, CandidatoComoMembro.DadoParentesco));

        IReadOnlyList<ItemDoCadastroDto> itens = (await cenario.ListarItensAsync(cadastro)).Itens;

        itens[0].DadosComprovados!.Select(static dado => dado.DadoCodigo).Should().Equal(Deficiencia);
        itens.Skip(1).Should().HaveCount(4).And.OnlyContain(static item => item.DadosComprovados == null);
        await cenario.Processo.Respostas.Received().LerDosEnviosAsync(Arg.Any<IReadOnlyCollection<RespostasDeEnvios>>(),
            Arg.Is<RespostasPedidas>(static pedidas => !pedidas.Dados.Contains(Cpf)
                && pedidas.SubitensPorGrupo.Values.All(static subitens => !subitens.Contains(NomeDoMembro) && !subitens.Contains(CpfDoMembro))),
            Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O dado comprovado sem resposta não muda se o documento é exigido, ainda que a pergunta seja obrigatória")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DadoNaoInformado_NaoMudaASituacao(bool comprova)
    {
        _cenario.Processo.CpfDoMembroObrigatorio = true;
        _cenario.Processo.ComMembro("mae", "MAE", "1980-01-01");
        CadastroALer cadastro = await ConvocarAsync(_cenario, Comprovando(_cenario, Familia, comprova ? [NomeDoMembro, CpfDoMembro] : []),
            Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (ParentescosDaFamilia, "MAE")));

        ItensDoCadastro obtido = await _cenario.ListarItensAsync(cadastro);

        obtido.Itens.Should().HaveCount(2).And.OnlyContain(static item => !item.Indefinida && item.Obrigatoria && !item.Dispensada);
        obtido.Analise.ADecidir.Should().HaveCount(2);
        if (comprova) Textos(obtido.Itens[0]).Should().Equal((NomeDoMembro, NomeDeQuemEDaFamilia), (CpfDoMembro, null));
    }

    [Fact(DisplayName = "O dado que só o documento comprova não aparece entre os que a pessoa declarou e a etapa analisa")]
    public async Task DadoComprovado_ForaDosDeclarados()
    {
        _cenario.Processo.Responder(Cid, "Q90");
        CadastroALer cadastro = await ConvocarAsync(_cenario, Comprovando(_cenario, null, Cid));

        Textos((await _cenario.ListarItensAsync(cadastro)).Itens.Single()).Should().Equal((Cid, "Q90"));
        (await _cenario.ListarDeclaradosAsync(cadastro)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado que quem consulta não pode ver é indicado sem acesso e sem valor")]
    public async Task ClasseNaoPermitida_SemAcesso()
    {
        _cenario.Processo.Responder(Cid, "Q90");
        CadastroALer cadastro = await ConvocarAsync(_cenario, Comprovando(_cenario, null, Cid));
        DocumentosEDadosDoCadastro lido = await _cenario.ObterAsync(cadastro);
        DadosDaVersao versao = DadosDaVersao.DosFormularios(cadastro.Cadastro.Versao.Lida, [.. cadastro.Cadastro.Versao.Configuracao.Coleta.Formularios]);

        DadoAnalisadoDto cid = lido.Documentos.Single().Comprovados!.ComoAparecem(versao, lido.DadosLidos with { Permissoes = DecisoesDaProjecao.Vazia })
            .Should().ContainSingle().Subject;

        (cid.DadoCodigo, cid.SemAcesso, cid.Valor).Should().Be((Cid, true, null));
    }

    [Fact(DisplayName = "A impressão dos registros não mostra as respostas")]
    public async Task Impressao_SemRespostas()
    {
        _cenario.Processo.Responder(Cid, "Q90").Responder(Cpf, CpfDaCandidata);
        ItensDoCadastro obtido = await _cenario.ListarItensAsync(await ConvocarAsync(_cenario, Comprovando(_cenario, null, Cpf, Cid)));

        string.Join('|', obtido.Itens.Single(), obtido.Lido.Documentos.Single(), obtido.Lido.Documentos.Single().Comprovados,
            string.Join('|', obtido.Itens.Single().DadosComprovados!)).Should().NotContainAny("Q90", CpfDaCandidata, "699.598.363-71");
    }

    private static (string Dado, string? Texto)[] Textos(ItemDoCadastroDto item) =>
        [.. item.DadosComprovados!.Select(static dado => (dado.DadoCodigo, dado.Valor?.GetString()))];

    /// <summary>A mãe, a própria pessoa candidata e um irmão.</summary>
    private static Task<CadastroALer> ConvocarComFamiliaAsync(CenarioDosDocumentosDoCadastro cenario, params RegraDeComprovacao[] regras)
    {
        cenario.Processo.FamiliaIncluiCandidato = true;
        cenario.Processo.ComFamiliar("mae", "MAE", NomeDaMaeNaFamilia, CpfDaMae).ComMembroCandidato("eu").ComFamiliar("irmao", "IRMAO", NomeDoIrmao, CpfDoIrmao);
        return ConvocarAsync(cenario, regras);
    }

    /// <summary>A exigência que vale para todos e declara os dados que o documento comprova; com o grupo, repete-se por pessoa dele.</summary>
    private static RegraDeComprovacao Comprovando(CenarioDosDocumentosDoCadastro cenario, string? grupo, params string[] dados) =>
        RegraDeComprovacao.CriarRegraDeDocumento(DocumentoExigidoDeTeste.Novo().NaEtapa(cenario.Etapa.Id)
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Sensivel)).ComDadosComprovados(dados).Criar().Value!, 0,
            grupoDoFormularioParaRepeticao: grupo).Value!;

    private static async Task<ItemDoCadastroDto> ItemAsync(CenarioDosDocumentosDoCadastro cenario, RegraDeComprovacao regra) =>
        (await cenario.ListarItensAsync(await ConvocarAsync(cenario, regra))).Itens.Should().ContainSingle().Subject;

    private static Task<CadastroALer> ConvocarAsync(CenarioDosDocumentosDoCadastro cenario, params RegraDeComprovacao[] regras) =>
        cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regras));
}
