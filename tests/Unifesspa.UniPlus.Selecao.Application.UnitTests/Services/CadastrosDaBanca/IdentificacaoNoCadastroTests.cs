namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;
using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>Quem são a pessoa candidata e as da família no cadastro aberto, conforme a banca.</summary>
public sealed class IdentificacaoNoCadastroTests
{
    private const string Civil = PersonasDeTeste.NomeFernandaDrumond;
    private const string Social = PersonasDeTeste.NomeSocialFernandaDrumond;
    private const string NomeDaMaeNaFamilia = PersonasDeTeste.NomeKevinCarvalho;
    private const string NomeDoIrmao = "Irmão de Teste";

    private static readonly string CpfDaCandidata = PersonasDeTeste.FernandaDrumond.Valor;
    private static readonly string CpfDaMae = PersonasDeTeste.KevinCarvalho.Valor;
    private static readonly string CpfDoIrmao = PersonasDeTeste.ErickIsaacRamos.Valor;

    private static readonly string[] CpfsNasDuasFormas = [.. new[] { PersonasDeTeste.FernandaDrumond, PersonasDeTeste.KevinCarvalho, PersonasDeTeste.ErickIsaacRamos }
        .SelectMany(static cpf => new[] { cpf.Valor, cpf.Formatado })];

    [Theory(DisplayName = "Toda banca recebe o nome civil, e o nome social só de quem o usa")]
    [InlineData(TipoDeBanca.AnaliseDocumental, true)]
    [InlineData(TipoDeBanca.AnaliseDocumental, false)]
    [InlineData(TipoDeBanca.Heteroidentificacao, true)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, true)]
    public async Task Nomes(TipoDeBanca tipo, bool desejaNomeSocial)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: tipo);
        cenario.Processo.ComNomes(Civil, Social, desejaNomeSocial);

        IdentificacaoNoCadastro identificacao = (await cenario.ObterAsync(await ConvocarAsync(cenario))).Identificacao;

        (identificacao.NomeCivil, identificacao.NomeSocial).Should().Be((Civil, desejaNomeSocial ? Social : null));
    }

    [Fact(DisplayName = "Sem resposta aos nomes e ao CPF, nada é informado")]
    public async Task SemRespostas_NadaInformado()
    {
        CenarioDosDocumentosDoCadastro cenario = new();

        IdentificacaoNoCadastro identificacao = (await cenario.ObterAsync(await ConvocarAsync(cenario))).Identificacao;

        (identificacao.NomeCivil, identificacao.NomeSocial, identificacao.Cpf, identificacao.Familiares.Count).Should().Be((null, null, null, 0));
    }

    [Theory(DisplayName = "O CPF da pessoa candidata sai completo na análise documental e na pré-análise, e não sai nas demais bancas")]
    [InlineData(TipoDeBanca.AnaliseDocumental, true)]
    [InlineData(TipoDeBanca.PreAnaliseDocumental, true)]
    [InlineData(TipoDeBanca.Heteroidentificacao, false)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, false)]
    public async Task Cpf_SoNaAnaliseENaPreAnalise(TipoDeBanca tipo, bool recebe)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: tipo);
        cenario.Processo.Responder(Cpf, CpfDaCandidata);

        DocumentosEDadosDoCadastro lido = await cenario.ObterAsync(await ConvocarAsync(cenario));

        lido.Identificacao.Cpf.Should().Be(recebe ? CpfDaCandidata : null);
    }

    [Theory(DisplayName = "O documento da mãe e o do irmão trazem cada um o nome e o CPF completo da própria pessoa, inclusive o da candidata")]
    [InlineData(TipoDeBanca.AnaliseDocumental, false)]
    [InlineData(TipoDeBanca.PreAnaliseDocumental, true)]
    public async Task DocumentosDaFamilia_CadaUmComAPropriaPessoa(TipoDeBanca tipo, bool desejaNomeSocial)
    {
        CenarioDosDocumentosDoCadastro cenario = ComFamilia(tipo);
        cenario.Processo.ComNomes(Civil, Social, desejaNomeSocial);
        CadastroALer cadastro = await ConvocarAsync(cenario, DeCadaPessoa(cenario));

        IReadOnlyList<ItemDoCadastroDto> itens = (await cenario.ListarItensAsync(cadastro)).Itens;

        itens.Select(static item => item.Pessoa).Should().Equal(
            DaFamilia("mae", "Integrante 1") with { Nome = NomeDaMaeNaFamilia, Cpf = CpfDaMae },
            DaFamilia("eu", "Pessoa candidata") with { Nome = desejaNomeSocial ? Social : Civil, Cpf = CpfDaCandidata },
            DaFamilia("irmao", "Integrante 2") with { Nome = NomeDoIrmao, Cpf = CpfDoIrmao });
    }

    [Fact(DisplayName = "O CPF da pessoa candidata e o de cada pessoa do grupo seguem o padrão publicado no contrato")]
    public async Task Cpfs_SeguemOPadraoDoContrato()
    {
        CenarioDosDocumentosDoCadastro cenario = ComFamilia(TipoDeBanca.AnaliseDocumental);
        cenario.Processo.ComNomes(Civil, Social, desejaNomeSocial: false);

        ItensDoCadastro obtido = await cenario.ListarItensAsync(await ConvocarAsync(cenario, DeCadaPessoa(cenario)));

        obtido.Lido.Identificacao.Cpf.Should().MatchRegex(PadraoPublicado("CadastroAbertoDto"));
        obtido.Itens.Should().HaveCount(3).And.AllSatisfy(
            static item => item.Pessoa!.Cpf.Should().MatchRegex(PadraoPublicado("PessoaDoItemDto")));
    }

    [Theory(DisplayName = "A heteroidentificação e a biopsicossocial não recebem CPF, nem nome de familiar, em nenhum campo")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task OutrasBancas_SemCpfNemFamiliar(TipoDeBanca tipo)
    {
        CenarioDosDocumentosDoCadastro cenario = ComFamilia(tipo);
        CadastroALer cadastro = await ConvocarAsync(cenario, DeCadaPessoa(cenario, (CpfDoMembro, CpfDaMae), (NomeDoMembro, NomeDoIrmao)),
            Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (Cpf, CpfDaCandidata)));

        ItensDoCadastro obtido = await cenario.ListarItensAsync(cadastro);

        obtido.Itens.Should().HaveCount(3);
        obtido.Lido.Identificacao.Familiares.Should().BeEmpty();
        (await RespostaAsync(cenario, cadastro, obtido)).Should().NotContainAny(CpfsNasDuasFormas).And.NotContain("***")
            .And.NotContain(NomeDaMaeNaFamilia).And.NotContain("Teste").And.NotContain("CPF");
    }

    [Theory(DisplayName = "A falta do CPF de um familiar não muda se o documento é exigido, ainda que o CPF seja obrigatório na versão da chamada")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CpfDoFamiliarNaoInformado_NaoMudaAExigencia(bool obrigatorio)
    {
        CenarioDosDocumentosDoCadastro cenario = new();
        cenario.Processo.CpfDoMembroObrigatorio = obrigatorio;
        cenario.Processo.ComMembro("mae", "MAE", "1980-01-01");
        CadastroALer cadastro = await ConvocarAsync(
            cenario, DeCadaPessoa(cenario), Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (ParentescosDaFamilia, "MAE")));

        IReadOnlyList<ItemDoCadastroDto> itens = (await cenario.ListarItensAsync(cadastro)).Itens;

        itens.Should().HaveCount(2).And.OnlyContain(static item => !item.Indefinida);
        (itens[0].Pessoa!.Nome, itens[0].Pessoa!.Cpf).Should().Be((NomeDeQuemEDaFamilia, null));
    }

    [Fact(DisplayName = "A impressão dos registros não mostra nome nem CPF")]
    public async Task Impressao_SemNomeNemCpf()
    {
        CenarioDosDocumentosDoCadastro cenario = ComFamilia(TipoDeBanca.AnaliseDocumental);
        cenario.Processo.ComNomes(Civil, Social, desejaNomeSocial: true);
        CadastroALer cadastro = await ConvocarAsync(cenario, DeCadaPessoa(cenario),
            Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (ConjuntoBasicoDaInscricao.Nome, Civil)));

        ItensDoCadastro obtido = await cenario.ListarItensAsync(cadastro);
        DadoAnalisadoDto nome = (await cenario.ListarDeclaradosAsync(cadastro)).Single().Itens.Single();

        string impresso = string.Join('|', obtido, obtido.Lido, obtido.Lido.Identificacao, nome, string.Join('|', obtido.Itens),
            string.Join('|', obtido.Itens.Select(static item => item.Pessoa)),
            string.Join('|', obtido.Lido.Documentos), string.Join('|', obtido.Lido.Identificacao.Familiares));
        impresso.Should().NotContainAny(CpfsNasDuasFormas).And.NotContain("***").And.NotContain(Civil).And.NotContain(Social).And.NotContain(NomeDaMaeNaFamilia).And.NotContain(NomeDoIrmao);
    }

    private static string PadraoPublicado(string esquema)
    {
        DirectoryInfo pasta = new(AppContext.BaseDirectory);
        while (!File.Exists(Path.Join(pasta.FullName, "contracts", "openapi.selecao.json")))
        {
            pasta = pasta.Parent!;
        }

        using JsonDocument contrato = JsonDocument.Parse(File.ReadAllText(Path.Join(pasta.FullName, "contracts", "openapi.selecao.json")));
        return contrato.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(esquema)
            .GetProperty("properties").GetProperty("cpf").GetProperty("pattern").GetString()!;
    }

    private static async Task<string> RespostaAsync(CenarioDosDocumentosDoCadastro cenario, CadastroALer cadastro, ItensDoCadastro obtido) =>
        JsonSerializer.Serialize(new
        {
            obtido.Itens,
            obtido.Lido.Identificacao.Cpf,
            Declarados = await cenario.ListarDeclaradosAsync(cadastro),
            Calculados = await cenario.ListarCalculadosAsync(cadastro),
        }, JsonSerializerOptions.Web);

    /// <summary>A mãe, a própria pessoa candidata e um irmão, com os CPFs e o da candidata também fora do grupo.</summary>
    private static CenarioDosDocumentosDoCadastro ComFamilia(TipoDeBanca tipo)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: tipo);
        cenario.Processo.FamiliaIncluiCandidato = true;
        cenario.Processo.Responder(Cpf, CpfDaCandidata).ComFamiliar("mae", "MAE", NomeDaMaeNaFamilia, CpfDaMae)
            .ComFamiliar("eu", CandidatoComoMembro.ProprioCandidato, Civil, CpfDaCandidata).ComFamiliar("irmao", "IRMAO", NomeDoIrmao, CpfDoIrmao);
        return cenario;
    }

    private static RegraDeComprovacao DeCadaPessoa(CenarioDosDocumentosDoCadastro cenario, params (string Dado, object Valor)[] alternativas) =>
        PorMembro(Familia, cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, alternativas);

    private static PessoaDoItemDto DaFamilia(string ocorrenciaId, string rotulo) => new(ocorrenciaId, rotulo) { GrupoCodigo = Familia };

    private static Task<CadastroALer> ConvocarAsync(CenarioDosDocumentosDoCadastro cenario, params RegraDeComprovacao[] regras) =>
        cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regras));
}
