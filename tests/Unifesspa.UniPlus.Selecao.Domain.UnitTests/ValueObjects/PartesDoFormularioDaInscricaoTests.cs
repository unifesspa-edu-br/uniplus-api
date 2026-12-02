namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.InscricaoDeTeste;

public sealed class PartesDoFormularioDaInscricaoTests
{
    [Fact]
    public void RecebeCorrecao_FormularioEnviado_IdentificaPreenchimento()
    {
        CorrecoesDaInscricao correcoes = Colecao([]);
        correcoes.RecebeCorrecao("INSCRICAO").Should().BeTrue();
        correcoes.RecebeCorrecao("AUSENTE").Should().BeFalse();
    }

    [Fact]
    public void DoFormulario_SemCorrecao_CriaComParteEnviadaUmaUnicaVez()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecoesDaInscricao correcoes = Colecao([]);
        CorrecaoPendente criada = correcoes.DoFormulario("INSCRICAO", enviado);
        criada.Formulario.Should().Be(enviado.ParteDoFormulario("INSCRICAO", true));
        correcoes.DoFormulario("INSCRICAO", enviado).Should().BeSameAs(criada);
        correcoes.Novas.Should().ContainSingle().Which.Should().BeSameAs(criada);
    }

    [Fact]
    public void DoFormulario_CorrecaoExistente_RetornaSemCriarOutra()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecaoPendente existente = CorrecaoPendente.Criar(InscricaoId, OutroId, enviado.ParteDoFormulario("OUTRO", false));
        CorrecoesDaInscricao correcoes = Colecao([existente]);
        correcoes.DoFormulario("OUTRO", enviado).Should().BeSameAs(existente);
        correcoes.Novas.Should().BeEmpty();
    }

    [Fact]
    public void MarcarRetirada_CorrecaoExistenteEMarcacaoRepetida_RegistraUmaAlteracao()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(InscricaoId, PrimeiroId, enviado.ParteDoFormulario("INSCRICAO", true));
        CorrecoesDaInscricao correcoes = Colecao([correcao]);
        Guid arquivoId = Guid.NewGuid();
        correcoes.MarcarRetirada("INSCRICAO", arquivoId, enviado);
        correcoes.MarcarRetirada("INSCRICAO", arquivoId, enviado);
        correcao.ArquivosRetirados.Should().ContainSingle().Which.Should().Be(arquivoId);
        correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(correcao);
        correcoes.Novas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("INSCRICAO", true)]
    [InlineData("OUTRO", false)]
    public void ComParte_ParteOriginal_RetornaFormularioIgual(string codigo, bool levaAsOpcoes)
    {
        FormularioDaInscricao formulario = Completo();
        formulario.ComParte(formulario.ParteDoFormulario(codigo, levaAsOpcoes), codigo).Should().Be(formulario);
    }

    [Fact]
    public void ParteDoFormulario_DadosEGruposDeOutroFormulario_ExcluiOutros()
    {
        FormularioDaInscricao parte = Completo().ParteDoFormulario("INSCRICAO", true);
        parte.Preenchimento.Respostas.Keys.Should().BeEquivalentTo(ConjuntoBasicoDaInscricao.Cpf, "A");
        parte.Preenchimento.Grupos.Keys.Should().Equal("G");
        parte.Derivados.Should().BeEmpty();
        parte.DefinicoesDasRespostas.Should().ContainKey("A");
        parte.FormulariosDasRespostas.FormularioDoDado("B").Should().Be("OUTRO");
    }

    [Fact]
    public void ParteDoFormulario_Opcoes_SomenteQuandoEscolhido()
    {
        FormularioDaInscricao formulario = Completo();
        formulario.ParteDoFormulario("INSCRICAO", true).Preenchimento.Opcoes.Should().Be(formulario.Preenchimento.Opcoes);
        formulario.ParteDoFormulario("OUTRO", false).Preenchimento.Opcoes.Should().Be(OpcoesDeCursoDaInscricao.Reidratar(null, null));
    }

    [Fact]
    public void ParteDoFormulario_Aceites_FiltraPeloCodigoDoFormulario()
    {
        Completo().ParteDoFormulario("OUTRO", false).Preenchimento.Aceites.Should().ContainSingle()
            .Which.FormularioCodigo.Should().Be("OUTRO");
    }

    [Fact]
    public void ComParte_DadoRetirado_RemoveSomenteEsseDado()
    {
        FormularioDaInscricao formulario = Completo();
        FormularioDaInscricao parte = formulario.ParteDoFormulario("INSCRICAO", true);
        parte = parte.ComPreenchimento(parte.Preenchimento.ComRespostas(new Dictionary<string, JsonElement>()));
        FormularioDaInscricao resultado = formulario.ComParte(parte, "INSCRICAO");
        resultado.Preenchimento.Respostas.Keys.Should().Equal("B");
        resultado.Preenchimento.Grupos.Keys.Should().BeEquivalentTo("G", "H");
    }

    [Fact]
    public void ComParte_CampoEGrupoAusentesNoEnvio_PreservaAcrescimosEMapeamentos()
    {
        FormularioDaInscricao parte = Completo();
        FormulariosDasRespostas mapaEnviado = new(new Dictionary<string, string> { ["B"] = "OUTRO" }, [], []);
        FormularioDaInscricao enviado = FormularioDaInscricao.Reidratar(parte.VersaoFormularioId,
            parte.Preenchimento.ComRespostas(new Dictionary<string, JsonElement> { ["B"] = JsonSerializer.SerializeToElement(2) })
                .ComGrupos(new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>()), parte.Derivados, new Dictionary<string, DefinicaoDaResposta>(), mapaEnviado);
        FormularioDaInscricao resultado = enviado.ComParte(parte, "INSCRICAO");
        resultado.Preenchimento.Respostas["A"].GetInt32().Should().Be(1);
        resultado.Preenchimento.Grupos["G"].Should().ContainSingle();
        resultado.FormulariosDasRespostas.FormularioDoDado("A").Should().Be("INSCRICAO");
        resultado.FormulariosDasRespostas.FormularioDoGrupo("G").Should().Be("INSCRICAO");
        resultado.DefinicoesDasRespostas.Should().ContainKey("A");
        resultado.ParteDoFormulario("INSCRICAO", false).Preenchimento.Grupos.Should().ContainKey("G");
    }

    [Fact]
    public void ComParte_DefinicaoEMapaDeOutroFormularioDivergentes_PreservaEnviado()
    {
        FormularioDaInscricao enviado = Completo();
        Dictionary<string, DefinicaoDaResposta> definicoes = new(enviado.DefinicoesDasRespostas)
        { ["A"] = new(TipoDoValorDeResposta.Numero, false, true) };
        FormulariosDasRespostas mapa = new(new Dictionary<string, string> { ["A"] = "TERCEIRO", ["B"] = "OUTRO" }, [], []);
        FormularioDaInscricao parte = FormularioDaInscricao.Reidratar(enviado.VersaoFormularioId, enviado.Preenchimento,
            enviado.Derivados, definicoes, mapa);
        FormularioDaInscricao resultado = enviado.ComParte(parte, "OUTRO");
        resultado.FormulariosDasRespostas.FormularioDoDado("A").Should().Be("INSCRICAO");
        resultado.DefinicoesDasRespostas["A"].Should().Be(enviado.DefinicoesDasRespostas["A"]);
        resultado.Preenchimento.Respostas["A"].GetInt32().Should().Be(1);
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 2)]
    public void Distribuir_PartesAlteradas_CriaUmaCorrecaoPorParte(bool alteraPrimeiro, bool alteraOutro, int quantidade)
    {
        FormularioDaInscricao enviado = Completo();
        CorrecoesDaInscricao correcoes = Colecao([]);
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas);
        if (alteraPrimeiro) respostas["A"] = JsonSerializer.SerializeToElement(10);
        if (alteraOutro) respostas["B"] = JsonSerializer.SerializeToElement(20);
        FormularioDaInscricao editado = enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas));
        correcoes.Distribuir(editado, enviado);
        correcoes.Novas.Should().HaveCount(quantidade);
        correcoes.Sobre(enviado).Should().Be(editado);
        correcoes.Alteradas.Should().BeEmpty();
    }

    [Fact]
    public void Distribuir_MetadadosReconstruidosEOutroFormularioAlterado_PreservaCorrecao()
    {
        FormularioDaInscricao completo = CompletoComCampoNaoRespondido();
        FormularioDaInscricao enviado = Completo();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(InscricaoId, PrimeiroId, enviado.ParteDoFormulario("INSCRICAO", true));
        CorrecoesDaInscricao correcoes = Colecao([correcao]);
        Dictionary<string, JsonElement> respostas = new(completo.Preenchimento.Respostas) { ["B"] = JsonSerializer.SerializeToElement(20) };
        correcoes.Distribuir(completo.ComPreenchimento(completo.Preenchimento.ComRespostas(respostas)), enviado);
        correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(correcao);
        correcoes.Novas.Should().ContainSingle().Which.PreenchimentoId.Should().Be(OutroId);
        correcoes.FormulariosComConteudoAlterado.Should().BeEquivalentTo("OUTRO");
        correcao.Formulario.Should().Be(completo.ParteDoFormulario("INSCRICAO", true));
        ConferirMetadadosNaLeitura(correcoes.Sobre(enviado));
    }

    private static void ConferirMetadadosNaLeitura(FormularioDaInscricao visao)
    {
        visao.DefinicoesDasRespostas.Should().ContainKey("NAO_RESPONDIDO");
        visao.FormulariosDasRespostas.FormularioDoDado("NAO_RESPONDIDO").Should().Be("INSCRICAO");
        visao.DefinicoesDasRespostas["A"].OpcoesPermitidas.Should().BeEquivalentTo("UM", "DOIS");
    }

    [Fact]
    public void Distribuir_MetadadosReconstruidosEConteudoAlterado_AtualizaCorrecao()
    {
        FormularioDaInscricao enviado = Completo();
        FormularioDaInscricao completo = CompletoComCampoNaoRespondido();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(InscricaoId, PrimeiroId, enviado.ParteDoFormulario("INSCRICAO", true));
        CorrecoesDaInscricao correcoes = Colecao([correcao]);
        FormularioDaInscricao anterior = correcao.Formulario;
        Dictionary<string, JsonElement> respostas = new(completo.Preenchimento.Respostas) { ["A"] = JsonSerializer.SerializeToElement(10) };
        correcoes.Distribuir(completo.ComPreenchimento(completo.Preenchimento.ComRespostas(respostas)), enviado);
        correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(correcao);
        correcoes.FormulariosComConteudoAlterado.Should().BeEquivalentTo("INSCRICAO");
        correcoes.Novas.Should().BeEmpty();
        correcao.Formulario.Should().NotBeSameAs(anterior);
        correcao.Formulario.Preenchimento.Respostas["A"].GetInt32().Should().Be(10);
    }

    private static FormularioDaInscricao CompletoComCampoNaoRespondido()
    {
        FormularioDaInscricao original = Completo();
        Dictionary<string, string> dados = new(original.FormulariosDasRespostas.Dados) { ["NAO_RESPONDIDO"] = "INSCRICAO" };
        FormulariosDasRespostas mapa = new(dados, original.FormulariosDasRespostas.Grupos, original.FormulariosDasRespostas.FasesDosFormularios);
        Dictionary<string, DefinicaoDaResposta> definicoes = new(original.DefinicoesDasRespostas)
        {
            ["NAO_RESPONDIDO"] = new(TipoDoValorDeResposta.Texto, false, false),
            ["A"] = new(TipoDoValorDeResposta.Texto, false, false) { OpcoesPermitidas = new HashSet<string> { "UM", "DOIS" } },
        };
        return FormularioDaInscricao.Reidratar(original.VersaoFormularioId, original.Preenchimento, original.Derivados, definicoes, mapa);
    }

    [Fact]
    public void Distribuir_CorrecaoExistente_AtualizaParteEPreservaEnviado()
    {
        FormularioDaInscricao enviado = Completo();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(InscricaoId, PrimeiroId, enviado.ParteDoFormulario("INSCRICAO", true));
        CorrecoesDaInscricao correcoes = Colecao([correcao]);
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas) { ["A"] = JsonSerializer.SerializeToElement(10) };
        FormularioDaInscricao editado = enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas));
        correcoes.Distribuir(editado, enviado);
        correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(correcao);
        correcoes.Novas.Should().BeEmpty();
        correcoes.Sobre(enviado).Should().Be(editado);
        enviado.Preenchimento.Respostas["A"].GetInt32().Should().Be(1);
    }

    [Fact]
    public void Distribuir_DoisFormularios_OpcoesFicamSomenteNoFormularioDoCpf()
    {
        FormularioDaInscricao enviado = Completo();
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas) { ["A"] = JsonSerializer.SerializeToElement(10), ["B"] = JsonSerializer.SerializeToElement(20) };
        CorrecoesDaInscricao correcoes = Colecao([]);
        correcoes.Distribuir(enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas)), enviado);
        correcoes.Novas.Single(c => c.PreenchimentoId == PrimeiroId).Formulario.Preenchimento.Opcoes.Should().Be(enviado.Preenchimento.Opcoes);
        correcoes.Novas.Single(c => c.PreenchimentoId == OutroId).Formulario.Preenchimento.Opcoes.Should().Be(OpcoesDeCursoDaInscricao.Reidratar(null, null));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Distribuir_MunicipioEEnderecoDoEnvio_EvitaCorrecaoSemMudanca(bool alteraOutro, int quantidade)
    {
        FormularioDaInscricao enviado = ComMunicipioEEndereco();
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas)
        {
            ["MUNICIPIO"] = JsonDocument.Parse("\"1501402\"").RootElement.Clone(),
            ["ENDERECO"] = JsonDocument.Parse("{\"cep\":\"68500000\",\"cidade\":{\"codigoIbge\":\"1501402\",\"uf\":\"PA\"}}").RootElement.Clone(),
        };
        if (alteraOutro) respostas["B"] = JsonSerializer.SerializeToElement(20);
        CorrecoesDaInscricao correcoes = Colecao([]);
        Dictionary<string, DefinicaoDaResposta> definicoes = new(enviado.DefinicoesDasRespostas) { ["CAMPO_NAO_RESPONDIDO"] = new(TipoDoValorDeResposta.Texto, false, false) };
        FormularioDaInscricao editado = FormularioDaInscricao.Reidratar(enviado.VersaoFormularioId, enviado.Preenchimento.ComRespostas(respostas),
            enviado.Derivados, definicoes, enviado.FormulariosDasRespostas);
        correcoes.Distribuir(editado, enviado);
        correcoes.Novas.Should().HaveCount(quantidade);
        if (alteraOutro) correcoes.Novas.Single().PreenchimentoId.Should().Be(OutroId);
    }

    [Fact]
    public void Distribuir_MunicipioAlterado_CriaCorrecaoDoFormulario()
    {
        FormularioDaInscricao enviado = ComMunicipioEEndereco();
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas) { ["MUNICIPIO"] = JsonSerializer.SerializeToElement("1504208") };
        CorrecoesDaInscricao correcoes = Colecao([]);
        correcoes.Distribuir(enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas)), enviado);
        correcoes.Novas.Should().ContainSingle().Which.PreenchimentoId.Should().Be(PrimeiroId);
    }

    private static FormularioDaInscricao ComMunicipioEEndereco()
    {
        FormularioDaInscricao original = Completo();
        Dictionary<string, JsonElement> respostas = new(original.Preenchimento.Respostas)
        {
            ["MUNICIPIO"] = ValorDeMunicipio.Gravado("1501402", "Belém"),
            ["ENDERECO"] = JsonDocument.Parse("{\"cep\":\"68500000\",\"cidade\":{\"codigoIbge\":\"1501402\",\"nome\":\"Belém\",\"uf\":\"PA\"}}").RootElement.Clone(),
        };
        Dictionary<string, DefinicaoDaResposta> definicoes = new(original.DefinicoesDasRespostas)
        {
            ["MUNICIPIO"] = new(TipoDoValorDeResposta.Municipio, false, false),
            ["ENDERECO"] = new(TipoDoValorDeResposta.Endereco, false, false),
        };
        FormulariosDasRespostas mapa = new(new Dictionary<string, string> { [ConjuntoBasicoDaInscricao.Cpf] = "INSCRICAO", ["A"] = "INSCRICAO", ["B"] = "OUTRO", ["MUNICIPIO"] = "INSCRICAO", ["ENDERECO"] = "INSCRICAO" },
            new Dictionary<string, string> { ["G"] = "INSCRICAO", ["H"] = "OUTRO" }, new Dictionary<string, string> { ["INSCRICAO"] = "INSCRICAO", ["OUTRO"] = "INSCRICAO" });
        return FormularioDaInscricao.Reidratar(original.VersaoFormularioId, original.Preenchimento.ComRespostas(respostas), original.Derivados, definicoes, mapa);
    }

    private static readonly Guid InscricaoId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid PrimeiroId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid OutroId = Guid.Parse("20000000-0000-0000-0000-000000000003");

    private static CorrecoesDaInscricao Colecao(IEnumerable<CorrecaoPendente> existentes) => new(InscricaoId,
        new Dictionary<string, Guid> { ["INSCRICAO"] = PrimeiroId, ["OUTRO"] = OutroId }, existentes);

    private static Dictionary<string, JsonElement> Respostas() => new()
    {
        [ConjuntoBasicoDaInscricao.Cpf] = JsonSerializer.SerializeToElement("valor"),
        ["A"] = JsonSerializer.SerializeToElement(1),
        ["B"] = JsonSerializer.SerializeToElement(2)
    };

    private static FormularioDaInscricao Completo()
    {
        FormularioDaInscricao original = NovaInscricao().Formulario;
        Dictionary<string, JsonElement> respostas = Respostas();
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["G"] = [new("membro-1", new Dictionary<string, JsonElement> { ["A"] = JsonSerializer.SerializeToElement(1) })], ["H"] = [] };
        AceiteDeTermo[] aceites = [new("INSCRICAO", "T", Guid.Empty, "hash"), new("OUTRO", "T", Guid.Empty, "hash")];
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(Guid.Parse("10000000-0000-0000-0000-000000000001"), Guid.Parse("10000000-0000-0000-0000-000000000002")), respostas, grupos, aceites);
        FormulariosDasRespostas mapa = new(new Dictionary<string, string> { [ConjuntoBasicoDaInscricao.Cpf] = "INSCRICAO", ["A"] = "INSCRICAO", ["B"] = "OUTRO" },
            new Dictionary<string, string> { ["G"] = "INSCRICAO", ["H"] = "OUTRO" }, new Dictionary<string, string> { ["INSCRICAO"] = "INSCRICAO", ["OUTRO"] = "INSCRICAO" });
        return FormularioDaInscricao.Reidratar(original.VersaoFormularioId, preenchimento,
            new Dictionary<string, JsonElement> { ["D"] = JsonSerializer.SerializeToElement(3) },
            new Dictionary<string, DefinicaoDaResposta> { ["A"] = new(TipoDoValorDeResposta.Texto, false, false) }, mapa);
    }
}
