namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;
using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>Os dados calculados no cadastro aberto: os que a etapa da banca analisa, sem o dado de que são calculados.</summary>
public sealed class DadosCalculadosDoCadastroTests
{
    private const string DataDaCandidata = "2008-06-15";
    private const string CodigoDeMaraba = "1504208";

    private static readonly DateOnly DiaDoEnvio = new(2026, 12, 1);

    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "A idade na data do envio que a exigência cita aparece como dado da pessoa candidata, sem a data de nascimento")]
    public async Task IdadeNoEnvio_DaCandidata()
    {
        ComIdadeNoEnvio(_cenario);
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (IdadeNoEnvio, 18)));

        IReadOnlyList<DadosCalculadosDaPessoaDto> calculados = await _cenario.ListarCalculadosAsync(cadastro);

        DadoAnalisadoDto idade = calculados.Should().ContainSingle().Subject.Itens.Should().ContainSingle().Subject;
        (idade.DadoCodigo, idade.Rotulo, idade.Tipo.Codigo, idade.SemAcesso, idade.Valor!.Value.GetString())
            .Should().Be((IdadeNoEnvio, "Idade na data do envio", "NUMERO", false, "18"));
        Json(calculados).Should().NotContain("pessoa").And.NotContain(Nascimento).And.NotContain("2008").And.NotContain("null");
        (await _cenario.ListarDeclaradosAsync(cadastro)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A data de nascimento só aparece, entre os dados declarados, quando a exigência também a cita")]
    public async Task DataDeNascimentoCitada_ApareceNosDeclarados()
    {
        ComIdadeNoEnvio(_cenario);
        CadastroALer cadastro = await ConvocarAsync(
            _cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (IdadeNoEnvio, 18), (Nascimento, DataDaCandidata)));

        (await _cenario.ListarDeclaradosAsync(cadastro)).Single().Itens.Select(static item => item.DadoCodigo).Should().Equal(Nascimento);
        Codigos(await _cenario.ListarCalculadosAsync(cadastro)).Should().Equal(IdadeNoEnvio);
    }

    [Theory(DisplayName = "O valor é o que a condição usou, calculado na data gravada, e não a idade de hoje nem a da data do edital")]
    [InlineData(FaixaEtaria)]
    [InlineData(IdadeNoEnvio)]
    public async Task ValorGravado_NaoERecalculado(string idade)
    {
        _cenario.Processo.Responder(Nascimento, DataDaCandidata).ComIdadeGravada(idade, 17, new DateOnly(2025, 12, 31));
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (idade, 17)));

        (await _cenario.ListarCalculadosAsync(cadastro)).Single().Itens.Single().Valor!.Value.GetString().Should().Be("17");
    }

    [Fact(DisplayName = "A idade de familiar traz a referência e o rótulo do documento dele, e o familiar sem exigência não aparece")]
    public async Task IdadeDeFamiliar_MesmaPessoaDoDocumento()
    {
        _cenario.Processo.ComMembro("m-1", "IRMAO", "2010-01-01").ComMembro("m-2", "MAE", "1980-01-01");
        CadastroALer cadastro = await ConvocarAsync(_cenario, DeCadaFamiliar((IdadeDoMembro.Idade, 47)));

        IReadOnlyList<DadosCalculadosDaPessoaDto> calculados = await _cenario.ListarCalculadosAsync(cadastro);

        DadosCalculadosDaPessoaDto mae = calculados.Should().ContainSingle().Subject;
        mae.Pessoa.Should().Be(new PessoaDoItemDto("m-2", "Integrante 2") { GrupoCodigo = Familia });
        (await _cenario.ListarItensAsync(cadastro)).Itens.Single().Pessoa.Should().Be(mae.Pessoa! with { Nome = NomeDeQuemEDaFamilia });
        (mae.Itens.Single().DadoCodigo, mae.Itens.Single().Valor!.Value.GetString()).Should().Be((IdadeDoMembro.Idade, "47"));
        Json(calculados).Should().NotContain("m-1").And.NotContain("1980").And.NotContain("NASCIMENTO");
    }

    // Nascido em 15/12/2008: menor na data do envio e maior na data de referência da versão que a chamada segue.
    [Theory(DisplayName = "A data de referência da idade que muda entre o envio e a chamada não muda a idade gravada do familiar")]
    [InlineData(IdadeDoMembro.Idade, 17, "17")]
    [InlineData(IdadeDoMembro.Maioridade, false, "False")]
    public async Task ReferenciaMudaAposOEnvio_ValeAIdadeGravadaDoFamiliar(string dado, object gravado, string exibido)
    {
        _cenario.Processo.ComMembroComIdadeGravada("m-1", "2008-12-15", dado, gravado, DiaDoEnvio);
        CadastroALer cadastro = await ConvocarAsync(_cenario, DeCadaFamiliar((dado, gravado)));

        JsonElement valor = (await _cenario.ListarCalculadosAsync(cadastro)).Should().ContainSingle().Subject.Itens.Single().Valor!.Value;

        valor.ToString().Should().Be(exibido);
        (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle();
    }

    [Theory(DisplayName = "A maioridade citada aparece como sim ou não, sem a idade em anos")]
    [InlineData("1980-01-01", true)]
    [InlineData("2010-01-01", false)]
    public async Task Maioridade_NaoAbreAIdade(string nascimento, bool maior)
    {
        _cenario.Processo.ComMembro("m-1", "IRMAO", nascimento);
        CadastroALer cadastro = await ConvocarAsync(_cenario, DeCadaFamiliar((IdadeDoMembro.Maioridade, maior)));

        DadoAnalisadoDto maioridade = (await _cenario.ListarCalculadosAsync(cadastro)).Single().Itens.Should().ContainSingle().Subject;

        (maioridade.DadoCodigo, maioridade.Tipo.Codigo, maioridade.Valor!.Value.GetBoolean()).Should().Be((IdadeDoMembro.Maioridade, "SIM_OU_NAO", maior));
    }

    [Fact(DisplayName = "A pessoa candidata vem primeiro, e as da família na ordem em que foram informadas")]
    public async Task Pessoas_CandidataPrimeiro()
    {
        ComIdadeNoEnvio(_cenario).Processo.ComMembro("z", "MAE", "1980-01-01").ComMembro("a", "IRMAO", "1990-01-01");
        CadastroALer cadastro = await ConvocarAsync(
            _cenario, DeCadaFamiliar((IdadeDoMembro.Maioridade, true)), DaEtapa(ClassificacaoDeProtecao.Pessoal, (IdadeNoEnvio, 18)));

        (await _cenario.ListarCalculadosAsync(cadastro)).Select(static calculado => calculado.Pessoa)
            .Should().Equal(null, new PessoaDoItemDto("z", "Integrante 1") { GrupoCodigo = Familia }, new PessoaDoItemDto("a", "Integrante 2") { GrupoCodigo = Familia });
    }

    [Fact(DisplayName = "A pessoa candidata que é um dos familiares tem ali a idade calculada da data de nascimento dela")]
    public async Task CandidataNaFamilia_IdadeDaOcorrencia()
    {
        _cenario.Processo.FamiliaIncluiCandidato = true;
        _cenario.Processo.Responder(Nascimento, DataDaCandidata).ComMembro("eu", CandidatoComoMembro.ProprioCandidato, "1950-01-01");
        CadastroALer cadastro = await ConvocarAsync(_cenario, DeCadaFamiliar((IdadeDoMembro.Idade, 18)));

        DadosCalculadosDaPessoaDto candidata = (await _cenario.ListarCalculadosAsync(cadastro)).Should().ContainSingle().Subject;

        (candidata.Pessoa, candidata.Itens.Single().Valor!.Value.GetString()).Should().Be((new PessoaDoItemDto("eu", "Pessoa candidata") { GrupoCodigo = Familia }, "18"));
    }

    [Fact(DisplayName = "A idade que diz quem passa pela etapa aparece, ainda que nenhuma exigência a cite")]
    public async Task IdadeDoPublico_Aparece()
    {
        CenarioDosDocumentosDoCadastro cenario = ComIdadeNoEnvio(new(ExibicaoDeTeste.Quando(IdadeNoEnvio, Operador.MaiorIgual, 18)));

        Codigos(await cenario.ListarCalculadosAsync(await ConvocarAsync(cenario))).Should().Equal(IdadeNoEnvio);
    }

    [Fact(DisplayName = "A exigência que ainda não se sabe se vale não abre a idade, já conhecida, que ela cita")]
    public async Task ExigenciaIndefinida_NaoAbre()
    {
        ComIdadeNoEnvio(_cenario);
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id).ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal))
            .Condicional([NaMesmaAlternativa(IdadeNoEnvio, 18), NaMesmaAlternativa(RendaDeclarada, "BAIXA")]).Criar().Value!;
        CadastroALer cadastro = await ConvocarAsync(_cenario, RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!);

        (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Which.Indefinida.Should().BeTrue();
        (await _cenario.ListarCalculadosAsync(cadastro)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem saber se a pessoa passa pela etapa, nenhuma idade aparece, nem a da exigência que se aplica")]
    public async Task PublicoIndefinido_NaoAbre()
    {
        CenarioDosDocumentosDoCadastro cenario = ComIdadeNoEnvio(new(
            ExibicaoDeTeste.QuandoTodas((IdadeNoEnvio, Operador.Igual, 18), (RendaDeclarada, Operador.Igual, "BAIXA"))));
        CadastroALer cadastro = await ConvocarAsync(cenario, Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (IdadeNoEnvio, 18)));

        (await cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Which.Indefinida.Should().BeTrue();
        (await cenario.ListarCalculadosAsync(cadastro)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento de classe menor que a da idade também a abre")]
    public async Task DocumentoDeClasseMenor_TambemAbre()
    {
        ComIdadeNoEnvio(_cenario);
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Publico, (IdadeNoEnvio, 18)));

        Codigos(await _cenario.ListarCalculadosAsync(cadastro)).Should().Equal(IdadeNoEnvio);
    }

    [Fact(DisplayName = "A idade que quem consulta não pode ver é indicada sem acesso e sem valor")]
    public async Task ClasseNaoPermitida_SemAcesso()
    {
        ComIdadeNoEnvio(_cenario);
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (IdadeNoEnvio, 18)));
        DadosAnalisadosLidos lidos = (await _cenario.ListarItensAsync(cadastro)).Lido.DadosLidos;

        IReadOnlyList<DadosCalculadosDaPessoaDto> calculados = DadosCalculadosDoCadastro.Montar(
            cadastro.Cadastro.Versao, lidos with { Permissoes = DecisoesDaProjecao.Vazia });

        DadoAnalisadoDto idade = calculados.Single().Itens.Should().ContainSingle().Subject;
        (idade.DadoCodigo, idade.SemAcesso, idade.Valor).Should().Be((IdadeNoEnvio, true, null));
        Json(calculados).Should().NotContain("\"valor\"").And.NotContain("18");
    }

    [Fact(DisplayName = "O resumo da família que a etapa cita aparece como dado calculado, e não como declarado")]
    public async Task ResumoDaFamilia_Aparece()
    {
        CenarioDosDocumentosDoCadastro cenario = new(ExibicaoDeTeste.Quando(ParentescosDaFamilia, Operador.AlgumDe, new[] { "MAE" }));
        cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01");
        CadastroALer cadastro = await ConvocarAsync(cenario);

        (await cenario.ObterAsync(cadastro)).Dados.DoCandidato.Should().Equal(ParentescosDaFamilia);
        Codigos(await cenario.ListarCalculadosAsync(cadastro)).Should().Equal(ParentescosDaFamilia);
        (await cenario.ListarDeclaradosAsync(cadastro)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O município de residência aparece com o código e o nome que o envio gravou")]
    public async Task MunicipioDeResidencia_ApareceComONome()
    {
        JsonElement municipio = await MunicipioExibidoAsync(ValorDeMunicipio.Gravado(CodigoDeMaraba, "Marabá"));

        (municipio.GetProperty("codigo").GetString(), municipio.GetProperty("rotulo").GetString()).Should().Be((CodigoDeMaraba, "Marabá"));
    }

    [Fact(DisplayName = "O município gravado sem nome aparece pelo código")]
    public async Task MunicipioDeResidencia_SemNomeGravado_ApareceOCodigo()
    {
        JsonElement municipio = await MunicipioExibidoAsync(JsonSerializer.SerializeToElement(CodigoDeMaraba));

        (municipio.GetProperty("codigo").GetString(), municipio.GetProperty("rotulo").GetString()).Should().Be((CodigoDeMaraba, CodigoDeMaraba));
    }

    private async Task<JsonElement> MunicipioExibidoAsync(JsonElement gravado)
    {
        _cenario.Processo.ComMunicipioGravado(gravado);
        CadastroALer cadastro = await ConvocarAsync(_cenario, DaEtapa(ClassificacaoDeProtecao.Pessoal, (MunicipioDeResidencia, CodigoDeMaraba)));

        DadosCalculadosDaPessoaDto daCandidata = (await _cenario.ListarCalculadosAsync(cadastro)).Should().ContainSingle().Subject;
        daCandidata.Pessoa.Should().BeNull();
        return daCandidata.Itens.Should().ContainSingle(static item => item.DadoCodigo == MunicipioDeResidencia).Subject.Valor!.Value;
    }

    private static CenarioDosDocumentosDoCadastro ComIdadeNoEnvio(CenarioDosDocumentosDoCadastro cenario)
    {
        cenario.Processo.Responder(Nascimento, DataDaCandidata).ComIdadeGravada(IdadeNoEnvio, 18, DiaDoEnvio);
        return cenario;
    }

    private static Task<CadastroALer> ConvocarAsync(CenarioDosDocumentosDoCadastro cenario, params RegraDeComprovacao[] regras) =>
        cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regras));

    private RegraDeComprovacao DaEtapa(ClassificacaoDeProtecao documento, params (string Dado, object Valor)[] alternativas) =>
        Exigir(_cenario.Etapa.Id, documento, alternativas);

    private RegraDeComprovacao DeCadaFamiliar((string Dado, object Valor) condicao) =>
        PorMembro(Familia, _cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, condicao);

    private static CondicaoGatilho NaMesmaAlternativa(string dado, object valor) =>
        CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;

    private static IEnumerable<string> Codigos(IReadOnlyList<DadosCalculadosDaPessoaDto> calculados) =>
        calculados.SelectMany(static calculado => calculado.Itens).Select(static item => item.DadoCodigo);

    private static string Json(IReadOnlyList<DadosCalculadosDaPessoaDto> calculados) => JsonSerializer.Serialize(calculados, JsonSerializerOptions.Web);
}
