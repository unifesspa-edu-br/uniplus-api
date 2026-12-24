namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;
using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>O que a pessoa declarou, no cadastro aberto: só o que a etapa da banca analisa, com o CPF completo quando a banca o vê.</summary>
public sealed class DadosDeclaradosDoCadastroTests
{
    private const string Rg = "12.868.927-4";

    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "O dado que a exigência da etapa cita aparece na seção do formulário, e o de exigência que a banca não abre não aparece nem é indicado")]
    public async Task DadoDeOutraEtapa_NaoAparece()
    {
        _cenario.Processo.Responder(Escola, "PUBLICA").Responder(Deficiencia, "FISICA");
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA")),
            Exigir(Guid.CreateVersion7(), ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA")));

        IReadOnlyList<SecaoDeclaradaDto> secoes = await _cenario.ListarDeclaradosAsync(cadastro);

        SecaoDeclaradaDto secao = secoes.Should().ContainSingle().Subject;
        (secao.FormularioCodigo, secao.Codigo, secao.Grupos.Count).Should().Be(("INSCRICAO", FormularioDeTeste.Secao, 0));
        DadoAnalisadoDto escola = secao.Itens.Should().ContainSingle().Subject;
        (escola.DadoCodigo, escola.SemAcesso, escola.Valor!.Value.GetProperty("codigo").GetString()).Should().Be((Escola, false, "PUBLICA"));
        Json(secoes).Should().NotContain(Deficiencia).And.NotContain("FISICA");
    }

    [Theory(DisplayName = "A cor ou raça aparece na etapa cujo público ela define, como a heteroidentificação, e não onde nada que a banca abre a cita")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CorOuRaca_SoNaHeteroidentificacao(bool heteroidentificacao)
    {
        CenarioDosDocumentosDoCadastro cenario = new(heteroidentificacao ? ExibicaoDeTeste.Quando(CorOuRaca, Operador.Igual, "PARDA") : null);
        cenario.Processo.Responder(CorOuRaca, "PARDA");
        CadastroALer cadastro = await ConvocarAsync(cenario, Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));

        Codigos(await cenario.ListarDeclaradosAsync(cadastro)).Should().Equal(heteroidentificacao ? [CorOuRaca] : []);
    }

    [Theory(DisplayName = "A renda só aparece a quem foi convocado numa modalidade em que o edital pede o comprovante dela")]
    [InlineData("LB_PPI", true)]
    [InlineData("LI_PPI", false)]
    public async Task Renda_SoNasModalidadesPorRenda(string modalidade, bool aparece)
    {
        DocumentoExigido comprovante = DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id)
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal))
            .Condicional([Condicao(BancasDaChamadaDeTeste.ModalidadeDaConvocacao, "LB_PPI"), Condicao(RendaDeclarada, "BAIXA")]).Criar().Value!;
        CadastroALer cadastro = await _cenario.ConvocarAsync(
            _cenario.Processo.Publicar([_cenario.Etapa], RegraDeComprovacao.CriarRegraDeDocumento(comprovante, 0).Value!), modalidade);
        _cenario.EnviarHabilitacao(cadastro, "BAIXA");

        Codigos(await _cenario.ListarDeclaradosAsync(cadastro)).Should().Equal(aparece ? [RendaDeclarada] : []);
    }

    [Fact(DisplayName = "O documento de classe menor que a do dado também o abre")]
    public async Task DocumentoDeClasseMenor_TambemAbre()
    {
        _cenario.Processo.Responder(Deficiencia, "FISICA");
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (Deficiencia, "FISICA")));

        Codigos(await _cenario.ListarDeclaradosAsync(cadastro)).Should().Equal(Deficiencia);
    }

    [Fact(DisplayName = "O dado que a versão não classifica não aparece, ainda que a condição do público o cite")]
    public async Task DadoSemClasse_NaoAparece()
    {
        CenarioDosDocumentosDoCadastro cenario = new(ExibicaoDeTeste.Quando("DADO_SEM_CLASSE", Operador.Igual, "SIM"));
        cenario.Processo.Responder("DADO_SEM_CLASSE", "SIM");
        CadastroALer cadastro = await ConvocarAsync(cenario);

        (await cenario.ListarDeclaradosAsync(cadastro)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O número do RG que a exigência cita sai por extenso")]
    public async Task NumeroDoRg_PorExtenso()
    {
        _cenario.Processo.Responder(NumeroDoRg, Rg);
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Identificador, (NumeroDoRg, Rg)));

        DadoAnalisadoDto rg = (await _cenario.ListarDeclaradosAsync(cadastro)).Single().Itens.Should().ContainSingle().Subject;

        (rg.DadoCodigo, rg.SemAcesso, rg.Valor!.Value.GetString()).Should().Be((NumeroDoRg, false, Rg));
    }

    [Theory(DisplayName = "Na análise documental, o nome que a exigência cita sai por extenso, e o CPF e o número da CIN, completos")]
    [InlineData(null, Cpf, "332.573.503-76")]
    [InlineData(null, ConjuntoBasicoDaInscricao.CinNumero, "332.573.503-76")]
    [InlineData(null, NomeDaMae, NomeDeQuemEDaFamilia)]
    [InlineData(null, ConjuntoBasicoDaInscricao.Nome, NomeDeQuemEDaFamilia)]
    [InlineData(Familia, NomeDoMembro, NomeDeQuemEDaFamilia)]
    [InlineData(Dependentes, CpfDoDependente, "332.573.503-76")]
    public async Task NomeECpf_NaAnaliseDocumental(string? grupo, string dado, string esperado)
    {
        ResponderNomesECpfs(_cenario);
        CadastroALer cadastro = await ConvocarAsync(_cenario, CitandoORespondido(_cenario, grupo, dado));

        IReadOnlyList<SecaoDeclaradaDto> secoes = await _cenario.ListarDeclaradosAsync(cadastro);

        SecaoDeclaradaDto secao = secoes.Should().ContainSingle().Subject;
        DadoAnalisadoDto declarado = secao.Itens.Concat(secao.Grupos.SelectMany(static g => g.Ocorrencias).SelectMany(static pessoa => pessoa.Itens))
            .Should().ContainSingle().Subject;
        (declarado.DadoCodigo, declarado.SemAcesso, declarado.Valor!.Value.GetString()).Should().Be((dado, false, esperado));
    }

    [Theory(DisplayName = "Na heteroidentificação e na biopsicossocial, o CPF e os dados da família não aparecem, ainda que uma exigência os cite")]
    [InlineData(TipoDeBanca.Heteroidentificacao, null, Cpf)]
    [InlineData(TipoDeBanca.Heteroidentificacao, null, ConjuntoBasicoDaInscricao.CinNumero)]
    [InlineData(TipoDeBanca.Heteroidentificacao, Familia, NomeDoMembro)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, null, Cpf)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, Familia, CandidatoComoMembro.DadoParentesco)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, Dependentes, CpfDoDependente)]
    public async Task CpfEFamilia_NasOutrasBancas(TipoDeBanca tipo, string? grupo, string dado)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: tipo);
        ResponderNomesECpfs(cenario);
        CadastroALer cadastro = await ConvocarAsync(cenario, CitandoORespondido(cenario, grupo, dado));

        ItensDoCadastro itens = await cenario.ListarItensAsync(cadastro);

        itens.Itens.Should().ContainSingle().Which.Indefinida.Should().BeFalse();
        SecoesDeclaradasDoCadastro.Montar(cadastro.Cadastro.Versao, itens.Lido.DadosLidos).Should().BeEmpty();
    }

    private static void ResponderNomesECpfs(CenarioDosDocumentosDoCadastro cenario)
    {
        string cpf = PersonasDeTeste.KevinCarvalho.Valor;
        cenario.Processo.ComNomes(NomeDeQuemEDaFamilia, "Nome social de teste", desejaNomeSocial: false)
            .Responder(Cpf, cpf).Responder(ConjuntoBasicoDaInscricao.CinNumero, cpf).Responder(NomeDaMae, NomeDeQuemEDaFamilia)
            .ComMembro("m-1", "MAE", "1980-01-01").ComDependente("d-1", cpf);
    }

    /// <summary>A exigência que se aplica pela resposta dada ao dado.</summary>
    private static RegraDeComprovacao CitandoORespondido(CenarioDosDocumentosDoCadastro cenario, string? grupo, string dado) =>
        PorMembro(grupo, cenario.Etapa.Id, ClassificacaoDeProtecao.Sensivel, (dado, dado switch
        {
            Cpf or CpfDoDependente or ConjuntoBasicoDaInscricao.CinNumero => PersonasDeTeste.KevinCarvalho.Valor,
            CandidatoComoMembro.DadoParentesco => "MAE",
            _ => NomeDeQuemEDaFamilia,
        }));

    [Fact(DisplayName = "A pessoa da família aparece com a referência e o rótulo dos documentos dela, na numeração de todas as informadas")]
    public async Task Familia_MesmaPessoaDosDocumentos()
    {
        CadastroALer cadastro = await ConvocarComFamiliaAsync();

        GrupoDeclaradoDto familia = (await _cenario.ListarDeclaradosAsync(cadastro)).Single().Grupos.Single();

        familia.Codigo.Should().Be(Familia);
        (string Id, string Titulo)[] pessoas = [.. familia.Ocorrencias.Select(static pessoa => (pessoa.Id, pessoa.Titulo))];
        pessoas.Should().Equal(("eu", "Pessoa candidata"), ("m-2", "Integrante 2"));
        pessoas.Should().Equal((await _cenario.ListarItensAsync(cadastro)).Itens.Select(static item => (item.Pessoa!.OcorrenciaId, item.Pessoa.Rotulo)));
    }

    [Fact(DisplayName = "De cada pessoa da família só sai o que a exigência dela cita, e de quem não tem exigência não sai nada")]
    public async Task Familia_SoODadoCitado()
    {
        IReadOnlyList<SecaoDeclaradaDto> secoes = await _cenario.ListarDeclaradosAsync(await ConvocarComFamiliaAsync());

        secoes.Single().Grupos.Single().Ocorrencias.Should().HaveCount(2).And
            .OnlyContain(static pessoa => pessoa.Itens.Single().DadoCodigo == CandidatoComoMembro.DadoParentesco);
        Json(secoes).Should().NotContain("m-1").And.NotContain("2010").And.NotContain(NomeDeQuemEDaFamilia);
    }

    [Fact(DisplayName = "A idade calculada não é declaração: aparece nos dados calculados, e a data de nascimento lida para calculá-la não aparece")]
    public async Task DadoCalculado_NaoEDeclarado()
    {
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01");
        CadastroALer cadastro = await ConvocarAsync(_cenario,
            PorMembro(Familia, _cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (IdadeDoMembro.Idade, 47)));

        (await _cenario.ObterAsync(cadastro)).Dados.PorOcorrencia[(Familia, "m-1")].Should().Equal(IdadeDoMembro.Idade);
        (await _cenario.ListarDeclaradosAsync(cadastro)).Should().BeEmpty();
        (await _cenario.ListarCalculadosAsync(cadastro)).Single().Itens.Single().DadoCodigo.Should().Be(IdadeDoMembro.Idade);
    }

    [Fact(DisplayName = "O dado analisado que quem consulta não pode ver é indicado sem acesso e sem valor")]
    public async Task ClasseNaoPermitida_SemAcesso()
    {
        _cenario.Processo.Responder(Deficiencia, "FISICA");
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA")));
        DadosAnalisadosLidos lidos = (await _cenario.ListarItensAsync(cadastro)).Lido.DadosLidos;

        IReadOnlyList<SecaoDeclaradaDto> secoes = SecoesDeclaradasDoCadastro.Montar(
            cadastro.Cadastro.Versao, lidos with { Permissoes = DecisoesDaProjecao.Vazia });

        DadoAnalisadoDto deficiencia = secoes.Single().Itens.Should().ContainSingle().Subject;
        (deficiencia.DadoCodigo, deficiencia.SemAcesso, deficiencia.Valor).Should().Be((Deficiencia, true, null));
        Json(secoes).Should().NotContain("\"valor\"").And.NotContain("FISICA");
    }

    [Fact(DisplayName = "O formulário respondido em convocação anterior também traz o dado, em seção separada da inscrição")]
    public async Task ConvocacaoAnterior_SecoesPorFormulario()
    {
        _cenario.Processo.Responder(Escola, "PUBLICA");
        CadastroALer anterior = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"), (RendaDeclarada, "BAIXA")));
        _cenario.EnviarHabilitacao(anterior, "BAIXA");
        CadastroALer atual = await _cenario.ConvocarAsync(anterior.Cadastro.Versao.VersaoConfiguracaoId);

        IReadOnlyList<SecaoDeclaradaDto> secoes = await _cenario.ListarDeclaradosAsync(atual);

        secoes.Select(static secao => (secao.FormularioCodigo, secao.Itens.Single().DadoCodigo)).Should()
            .Equal(("INSCRICAO", Escola), (CenarioDosDocumentosDoCadastro.Habilitacao, RendaDeclarada));
    }

    /// <summary>A mãe, a própria pessoa candidata e um irmão, com um documento exigido só dos dois últimos, pelo parentesco.</summary>
    private Task<CadastroALer> ConvocarComFamiliaAsync()
    {
        _cenario.Processo.FamiliaIncluiCandidato = true;
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01").ComMembro("eu", CandidatoComoMembro.ProprioCandidato, "2008-01-01")
            .ComMembro("m-2", "IRMAO", "2010-01-01");
        return ConvocarAsync(_cenario, PorMembro(Familia, _cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal,
            (CandidatoComoMembro.DadoParentesco, "IRMAO"), (CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato)));
    }

    private static Task<CadastroALer> ConvocarAsync(CenarioDosDocumentosDoCadastro cenario, params RegraDeComprovacao[] regras) =>
        cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regras));

    private RegraDeComprovacao DaEtapa(ClassificacaoDeProtecao documento, params (string Dado, object Valor)[] alternativas) =>
        Exigir(_cenario.Etapa.Id, documento, alternativas);

    private static CondicaoGatilho Condicao(string dado, string valor) =>
        CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;

    private static IEnumerable<string> Codigos(IReadOnlyList<SecaoDeclaradaDto> secoes) =>
        secoes.SelectMany(static secao => secao.Itens).Select(static item => item.DadoCodigo);

    private static string Json(IReadOnlyList<SecaoDeclaradaDto> secoes) => JsonSerializer.Serialize(secoes, JsonSerializerOptions.Web);
}
