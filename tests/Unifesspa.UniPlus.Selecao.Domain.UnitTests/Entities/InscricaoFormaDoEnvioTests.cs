namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class InscricaoFormaDoEnvioTests
{
    private static readonly DateTimeOffset Instante = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly RespostasAdmitidas Admitidas = new(
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal)
        {
            ["CAMPO"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false),
            ["NOME_MEMBRO"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false),
        },
        new HashSet<string>(StringComparer.Ordinal) { "CAMPO" },
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);

    [Fact(DisplayName = "As recusas locais do envio não repetem a conferência da forma")]
    public void RecusasDoEnvio_RespostaForaDaForma_NaoIncluiARecusaDeForma()
    {
        Inscricao inscricao = NovaInscricao();

        IReadOnlyList<FieldError> recusas = inscricao.RecusasDoEnvio(Recebido(ValorForaDoFormato()), Admitidas, Apuracao());

        recusas.Should().NotContain(e => e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);
    }

    [Fact(DisplayName = "As recusas locais do envio não incluem o endereço, que se confere uma vez, antes")]
    public void RecusasDoEnvio_EnderecoInvalido_NaoIncluiARecusaDeEndereco()
    {
        Inscricao inscricao = NovaInscricao();

        IReadOnlyList<FieldError> recusas = inscricao.RecusasDoEnvio(Recebido(EnderecoSemCep()), AdmitidasComEndereco, Apuracao());

        recusas.Should().NotContain(e => e.Error.Code == InscricaoErrorCodes.EnderecoSemCep);
    }

    [Fact(DisplayName = "O envio recusa por conta própria o endereço sem CEP, uma só vez")]
    public void Submeter_EnderecoSemCep_RecusaUmaVez()
    {
        Inscricao inscricao = NovaInscricao();

        Result<ComprovanteInscricao> resultado = inscricao.Submeter("000123", Recebido(EnderecoSemCep()), AdmitidasComEndereco, Apuracao(),
            PrecondicaoIfMatch.DeTags([inscricao.ETag]), Instante);

        resultado.Errors.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.EnderecoSemCep && e.Field == "ENDERECO");
    }

    [Fact(DisplayName = "O endereço do envio se confere sobre o gravado mesclado com o recebido")]
    public void RecusasDoEnderecoEnviado_GravadoValido_ConfereORecebidoENaoOGravadoSozinho()
    {
        Inscricao inscricao = NovaInscricao();
        Dictionary<string, JsonElement> valido = new(StringComparer.Ordinal) { ["ENDERECO"] = JsonSerializer.SerializeToElement(new { cep = "99999-000", logradouro = "Rua Exemplo", bairro = "Bairro Modelo" }) };
        inscricao.Salvar(Recebido(valido), AdmitidasComEndereco, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();

        inscricao.Formulario.Preenchimento.RecusasDoEnderecoEnviado(new Dictionary<string, JsonElement>(StringComparer.Ordinal), AdmitidasComEndereco).Should().BeEmpty();
        inscricao.Formulario.Preenchimento.RecusasDoEnderecoEnviado(EnderecoSemCep(), AdmitidasComEndereco).Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.EnderecoSemCep);
    }

    [Fact]
    public void RecusasDoEnderecoEnviado_ComponentesApagadosDepoisDoPreenchimento_RecusaAmbos()
    {
        Inscricao inscricao = NovaInscricao();
        Dictionary<string, JsonElement> preenchido = new() { ["ENDERECO"] = JsonSerializer.SerializeToElement(new { cep = "99999-000", logradouro = "Rua Exemplo", bairro = "Bairro Modelo" }) };
        inscricao.Salvar(Recebido(preenchido), AdmitidasComEndereco, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        Dictionary<string, JsonElement> apagado = new() { ["ENDERECO"] = JsonSerializer.SerializeToElement(new { cep = "99999-000", logradouro = "", bairro = "", origem = "geo-api" }) };

        inscricao.Formulario.Preenchimento.RecusasDoEnderecoEnviado(apagado, AdmitidasComEndereco).Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("ENDERECO.logradouro", InscricaoErrorCodes.EnderecoLogradouroObrigatorio),
            ("ENDERECO.bairro", InscricaoErrorCodes.EnderecoBairroObrigatorio));
    }

    [Fact(DisplayName = "O envio recusa por conta própria o valor fora do formato, uma só vez")]
    public void Submeter_ValorForaDoFormato_RecusaUmaVez()
    {
        Inscricao inscricao = NovaInscricao();

        Result<ComprovanteInscricao> resultado = Enviar(inscricao, Recebido(ValorForaDoFormato()));

        resultado.Errors.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo && e.Field == "CAMPO");
    }

    [Fact(DisplayName = "O envio recusa o campo que só existe em grupo respondido no nível de cima")]
    public void Submeter_CampoDeGrupoRespondidoNoNivelDeCima_RecusaUmaVez()
    {
        Inscricao inscricao = NovaInscricao();
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { ["NOME_MEMBRO"] = JsonSerializer.SerializeToElement("valor") };

        Result<ComprovanteInscricao> resultado = Enviar(inscricao, Recebido(respostas));

        resultado.Errors.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.DadoSoDeGrupo && e.Field == "NOME_MEMBRO");
    }

    [Fact(DisplayName = "O envio sem recusas emite o comprovante")]
    public void Submeter_SemRecusas_EmiteComprovante()
    {
        Inscricao inscricao = NovaInscricao();
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { ["CAMPO"] = JsonSerializer.SerializeToElement("valor") };

        Result<ComprovanteInscricao> resultado = Enviar(inscricao, Recebido(respostas));

        resultado.IsSuccess.Should().BeTrue();
        inscricao.Estado.NumeroInscricao.Should().Be("000123");
    }

    [Fact]
    public void RecusasDeForma_RespostaGuardadaOcultaDepoisVisivel_RecusaValorRepetido()
    {
        Inscricao inscricao = NovaInscricao();
        RespostasAdmitidas admitidas = AdmitidasComEscolha();
        AvaliacaoFormulario oculto = AvaliacaoDoCampo(Ternario.Falso);
        PreenchimentoDoCandidato recebido = Recebido(new Dictionary<string, JsonElement> { ["CAMPO"] = JsonSerializer.SerializeToElement(new[] { "A", "A" }) });
        inscricao.Salvar(recebido.ComAvaliacao(oculto), admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        IReadOnlyDictionary<string, JsonElement> mesclado = inscricao.Formulario.Preenchimento.RespostasAposMesclar(new Dictionary<string, JsonElement>());
        AvaliacaoFormulario visivel = AvaliacaoDoCampo(Ternario.Verdadeiro);
        List<FieldError> erros = PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(
            PreenchimentoDoCandidato.RecusasDeForma(mesclado, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), admitidas, envio: true)
                .Where(PreenchimentoDoCandidato.EhRecusaDeValor), visivel);
        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("CAMPO[1]", InscricaoErrorCodes.ValorRepetido));
    }

    [Fact]
    public void Salvar_ValorOcultoForaDoTipo_RemoveValorAnterior()
    {
        Inscricao inscricao = NovaInscricao();
        PreenchimentoDoCandidato valido = Recebido(new Dictionary<string, JsonElement> { ["CAMPO"] = JsonSerializer.SerializeToElement("anterior") });
        inscricao.Salvar(valido, Admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        Result resultado = inscricao.Salvar(Recebido(ValorForaDoFormato()).ComAvaliacao(AvaliacaoDoCampo(Ternario.Falso)), Admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag]));
        resultado.IsSuccess.Should().BeTrue();
        inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("CAMPO");
    }

    [Fact]
    public void Salvar_ValorOcultoValido_ContinuaGuardado()
    {
        Inscricao inscricao = NovaInscricao();
        PreenchimentoDoCandidato recebido = Recebido(new Dictionary<string, JsonElement> { ["CAMPO"] = JsonSerializer.SerializeToElement("válido") });
        inscricao.Salvar(recebido.ComAvaliacao(AvaliacaoDoCampo(Ternario.Falso)), Admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        inscricao.Formulario.Preenchimento.Respostas["CAMPO"].GetString().Should().Be("válido");
    }

    [Fact]
    public void Salvar_ValorVisivelForaDoTipo_Recusa()
    {
        Inscricao inscricao = NovaInscricao();
        Result resultado = inscricao.Salvar(Recebido(ValorForaDoFormato()).ComAvaliacao(AvaliacaoDoCampo(Ternario.Verdadeiro)), Admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag]));
        resultado.Errors.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);
    }

    [Fact]
    public void Salvar_ValorForaDoTipoEmGrupoOculto_RemoveResposta()
    {
        Inscricao inscricao = NovaInscricao();
        RespostasAdmitidas admitidas = Admitidas with { SubitensPorGrupo = new Dictionary<string, IReadOnlySet<string>> { ["GRUPO"] = new HashSet<string> { "NOME_MEMBRO" } } };
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Grupos = [new AvaliacaoGrupo("GRUPO", "PAGINA", Ternario.Falso, Ternario.Falso, EstadoDado.NaoAplicavel, true, true, [])],
        };
        Result resultado = inscricao.Salvar(GrupoComTipoInvalido().ComAvaliacao(avaliacao), admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag]));
        resultado.IsSuccess.Should().BeTrue();
        inscricao.Formulario.Preenchimento.Grupos["GRUPO"].Should().ContainSingle().Which.Respostas.Should().NotContainKey("NOME_MEMBRO");
    }

    private static AvaliacaoFormulario AvaliacaoDoCampo(Ternario visibilidade) => FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
    {
        Itens = [new AvaliacaoItem("CAMPO", "PAGINA", visibilidade, Ternario.Falso, [])],
    };

    private static RespostasAdmitidas AdmitidasComEscolha() => Admitidas with
    {
        Definicoes = new Dictionary<string, DefinicaoDaResposta>
        {
            ["CAMPO"] = new(TipoDoValorDeResposta.Opcao, true, false)
            {
                OpcoesPermitidas = new HashSet<string> { "A" },
            },
        },
    };

    [Theory]
    [InlineData(false, Ternario.Falso)]
    [InlineData(true, Ternario.Falso)]
    [InlineData(false, Ternario.Indeterminado)]
    [InlineData(true, Ternario.Indeterminado)]
    public void Preenchimento_CampoNaoVisivelComTipoInvalido_NaoRecusa(bool envio, Ternario visibilidade)
    {
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Itens = [new AvaliacaoItem("CAMPO", "PAGINA", visibilidade, Ternario.Falso, [])],
        };
        ConferirOculto(envio, Recebido(ValorForaDoFormato()), Admitidas, avaliacao);
    }

    [Theory]
    [InlineData(Ternario.Falso)]
    [InlineData(Ternario.Indeterminado)]
    public void SemRecusasDeValoresOcultos_GrupoNaoVisivel_PreservaARecusaDoCampoVisivel(Ternario visibilidade)
    {
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Grupos = [new AvaliacaoGrupo("GRUPO", "PAGINA", visibilidade, Ternario.Falso,
                EstadoDado.NaoAplicavel, true, true, [])],
        };
        FieldError tipoOculto = new("GRUPO.membro.CAMPO", new DomainError(InscricaoErrorCodes.ValorForaDoTipo, "tipo"));
        FieldError escolhaOculta = new("GRUPO.membro.OUTRO[0]", new DomainError(InscricaoErrorCodes.OpcaoNaoPermitida, "opção"));
        FieldError visivel = new("CAMPO", new DomainError(InscricaoErrorCodes.ValorForaDoTipo, "tipo"));

        PreenchimentoDoCandidato.SemRecusasDeValoresOcultos([tipoOculto, escolhaOculta, visivel], avaliacao).Should().Equal(visivel);
    }

    [Fact]
    public void SemRecusasDeValoresOcultos_SubitemIndeterminado_PreservaRecusaDoSubitemVisivel()
    {
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Grupos = [new AvaliacaoGrupo("GRUPO", "PAGINA", Ternario.Verdadeiro, Ternario.Falso,
                EstadoDado.Resolvido, true, true, [new AvaliacaoOcorrencia("membro",
                    [new AvaliacaoItem("CAMPO", "PAGINA", Ternario.Indeterminado, Ternario.Falso, []),
                     new AvaliacaoItem("OUTRO", "PAGINA", Ternario.Verdadeiro, Ternario.Falso, [])],
                    new Dictionary<string, DadoResolvido>(), EstadoDado.Resolvido)])],
        };
        FieldError indeterminado = new("GRUPO.membro.CAMPO[0]", new DomainError(InscricaoErrorCodes.OpcaoNaoPermitida, "opção"));
        FieldError visivel = new("GRUPO.membro.OUTRO", new DomainError(InscricaoErrorCodes.ValorForaDoTipo, "tipo"));

        PreenchimentoDoCandidato.SemRecusasDeValoresOcultos([indeterminado, visivel], avaliacao).Should().Equal(visivel);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Preenchimento_GrupoOcultoComTipoInvalido_NaoRecusa(bool envio)
    {
        RespostasAdmitidas admitidas = Admitidas with
        {
            SubitensPorGrupo = new Dictionary<string, IReadOnlySet<string>> { ["GRUPO"] = new HashSet<string> { "NOME_MEMBRO" } },
        };
        PreenchimentoDoCandidato recebido = GrupoComTipoInvalido();
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Grupos = [new AvaliacaoGrupo("GRUPO", "PAGINA", Ternario.Falso, Ternario.Falso, EstadoDado.NaoAplicavel, true, true, [])],
        };
        ConferirOculto(envio, recebido, admitidas, avaliacao);
    }

    private static PreenchimentoDoCandidato GrupoComTipoInvalido() => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>
        {
            ["GRUPO"] = [new("membro", new Dictionary<string, JsonElement> { ["NOME_MEMBRO"] = JsonSerializer.SerializeToElement(42) })],
        }, []);

    private static void ConferirOculto(bool envio, PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, AvaliacaoFormulario avaliacao)
    {
        Inscricao inscricao = NovaInscricao();
        PrecondicaoIfMatch precondicao = PrecondicaoIfMatch.DeTags([inscricao.ETag]);
        ApuracaoDoEnvio apuracao = new(FormularioDeTeste.AvaliacaoSemOcultos with { Formulario = avaliacao },
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), []);
        IReadOnlyList<FieldError> erros = envio
            ? inscricao.Submeter("000123", recebido.ComAvaliacao(avaliacao), admitidas, apuracao, precondicao, Instante).Errors
            : inscricao.Salvar(recebido.ComAvaliacao(avaliacao), admitidas, precondicao).Errors;
        erros.Should().NotContain(e => e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);
    }

    private static RespostasAdmitidas AdmitidasComEndereco => Admitidas with
    {
        Definicoes = new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal)
        {
            ["ENDERECO"] = new(TipoDoValorDeResposta.Endereco, Multivalorado: false, Identificador: false),
        },
        DoNivelSuperior = new HashSet<string>(StringComparer.Ordinal) { "ENDERECO" },
    };

    private static Dictionary<string, JsonElement> EnderecoSemCep() =>
        new(StringComparer.Ordinal) { ["ENDERECO"] = JsonSerializer.SerializeToElement(new { cep = "", complemento = "Bloco 1" }) };

    private static Result<ComprovanteInscricao> Enviar(Inscricao inscricao, PreenchimentoDoCandidato recebido) =>
        inscricao.Submeter("000123", recebido, Admitidas, Apuracao(), PrecondicaoIfMatch.DeTags([inscricao.ETag]), Instante);

    private static ApuracaoDoEnvio Apuracao() =>
        new(FormularioDeTeste.AvaliacaoSemOcultos, new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), []);

    private static PreenchimentoDoCandidato Recebido(Dictionary<string, JsonElement> respostas) =>
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas,
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []);

    private static Dictionary<string, JsonElement> ValorForaDoFormato() =>
        new(StringComparer.Ordinal) { ["CAMPO"] = JsonSerializer.SerializeToElement(42) };

    private static Inscricao NovaInscricao() => Inscricao.Iniciar(
        Guid.NewGuid(), PersonasDeTeste.FernandaDrumond, "conta-1", "https://issuer", Guid.NewGuid(), RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
}
