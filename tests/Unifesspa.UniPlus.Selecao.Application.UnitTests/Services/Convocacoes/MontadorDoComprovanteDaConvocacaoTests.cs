namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MontadorDoComprovanteDaConvocacaoTests
{
    private const string Habilitacao = CenarioDoRascunhoDaConvocacao.Formulario;
    private const string DadoDaHabilitacao = CenarioDoRascunhoDaConvocacao.Dado;
    private const string DadoDaInscricao = "APELIDO";
    private const string Familia = "FAMILIA";
    private const string NomeDoFamiliar = "NOME_MEMBRO_FAMILIA";
    private const string NomeDoPai = "José Exemplo";

    private static readonly RegraDeComprovacao LaudoDeCadaPessoa = RegraDeComprovacao.CriarRegraDeDocumento(
        DocumentoExigidoDeTeste.Novo().Criar().Value!, 0, grupoDoFormularioParaRepeticao: Familia).Value!;

    private static readonly DateTimeOffset InstanteDoEnvio = CenarioDoRascunhoDaConvocacao.Inicio.AddDays(1);

    private readonly CenarioDoRascunhoDaConvocacao _cenario = new(VersaoSimples());

    [Fact(DisplayName = "As seções do comprovante da convocação são as do formulário enviado, e não as da inscrição")]
    public async Task Montar_SecoesSaoAsDoFormularioDaConvocacao()
    {
        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(await EmitirAsync(), 1, 1));

        dto.Formulario.Secoes.SelectMany(static s => s.Itens).Should().ContainSingle()
            .Which.Valor!.Value.GetString().Should().Be("Pescadora");
        dto.Formulario.TermosAceitos.Should().ContainSingle().Which.Nome.Should().Be($"Termo VERACIDADE do formulário {Habilitacao}");
        dto.Formulario.Documentos.Should().ContainSingle().Which.Situacao.Should().Be("Enviado");
    }

    [Fact(DisplayName = "O titular sai com o nome gravado no comprovante e com o CPF mascarado e completo")]
    public async Task Montar_TitularDoComprovante()
    {
        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(await EmitirAsync(), 1, 1));

        dto.Candidato.Should().Be(new CandidatoDoComprovanteDto(
            "Fernanda Drumond", null, false, PersonasDeTeste.FernandaDrumond.Mascarado, PersonasDeTeste.FernandaDrumond.Valor));
    }

    [Fact(DisplayName = "O comprovante informa a convocação, com o curso da versão da chamada e a modalidade gravada no envio")]
    public async Task Montar_Convocacao()
    {
        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(await EmitirAsync(), 1, 1));

        dto.Convocacao.Should().Be(new ConvocacaoNoComprovanteDto(
            _cenario.ConvocacaoId, (await PedidoAsync()).Convocacao.Convocacao.FaseChave, _cenario.Oferta.OfertaCursoOrigemId,
            _cenario.Oferta.Nome, "LI_EP", "Escola pública"));
        dto.Processo.NomeDoProcesso.Should().Be("PSR 2027");
    }

    [Fact(DisplayName = "O envio traz o número, o instante e o código de verificação do comprovante, na posição lida")]
    public async Task Montar_EnvioEPosicao()
    {
        ComprovanteInscricao comprovante = await EmitirAsync();

        InscricaoNoComprovanteDaConvocacaoDto inscricao = (await MontarAsync(new ComprovanteNaPosicao(comprovante, 1, 2))).Inscricao;

        (inscricao.InscricaoId, inscricao.Numero, inscricao.Total, inscricao.Vale, inscricao.NumeroAnterior, inscricao.NumeroSeguinte)
            .Should().Be((_cenario.InscricaoId, 1, 2, false, (int?)null, (int?)2));
        (inscricao.Envio.NumeroInscricao, inscricao.Envio.EnviadoEm, inscricao.Envio.HashIntegridade)
            .Should().Be(("000123", comprovante.Instante, comprovante.HashIntegridade));
    }

    [Fact(DisplayName = "O documento por pessoa da inscrição sai com o título dela, e o grupo da inscrição não vira seção")]
    public async Task Montar_DocumentoPorPessoaDaInscricao_TituloSemSecao()
    {
        CenarioDoRascunhoDaConvocacao cenario = new(ComFamiliaNaInscricao());

        FormularioNoComprovanteDto formulario = (await MontarAsync(
            new ComprovanteNaPosicao(await EmitirAsync(cenario, "pai", Familiares()), 1, 1), cenario)).Formulario;

        formulario.Documentos.Should().ContainSingle().Which.Integrante.Should().Be("Integrante 2");
        formulario.Secoes.SelectMany(static s => s.Grupos).Should().BeEmpty();
    }

    [Fact(DisplayName = "A família perguntada no formulário da convocação sai com o nome informado, na ficha e no documento")]
    public async Task Montar_FamiliaNoFormularioDaConvocacao_SaiComONome()
    {
        CenarioDoRascunhoDaConvocacao cenario = new(ComFamiliaNoFormulario(Habilitacao, DadoColetadoDeTeste.Coletando(NomeDoFamiliar, 1)
            .DeTexto("LIVRE").ComObrigatoriedade(Obrigatoriedade.Nunca).ComClassificacao("PESSOAL").Construir()));
        ComprovanteInscricao emitido = await EmitirAsync(cenario, "pai", Familiares(NomeDoPai));

        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(emitido, 1, 1), cenario);

        dto.Formulario.Documentos.Should().ContainSingle().Which.Integrante.Should().Be(NomeDoPai);
        dto.Formulario.Secoes.SelectMany(static s => s.Grupos).Single().Ocorrencias.Select(static o => o.Titulo)
            .Should().Equal("Você (candidato)", "Integrante 1", NomeDoPai);
        dto.Inscricao.Envio.HashIntegridade.Should().Be(emitido.HashIntegridade);
        emitido.IntegridadeConfere().Should().BeTrue();
    }

    [Fact(DisplayName = "A pergunta e o grupo do formulário da convocação saem com a ordem deles, sem mudar o código de integridade")]
    public async Task Montar_PerguntaEGrupo_TrazemAOrdemDoFormularioDaConvocacao()
    {
        CenarioDoRascunhoDaConvocacao cenario = new(ComFamiliaNoFormulario(Habilitacao, DadoColetadoDeTeste.Coletando(NomeDoFamiliar, 1)
            .DeTexto("LIVRE").ComObrigatoriedade(Obrigatoriedade.Nunca).ComClassificacao("PESSOAL").Construir()));
        ComprovanteInscricao emitido = await EmitirAsync(cenario, "pai", Familiares(NomeDoPai));

        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(emitido, 1, 1), cenario);

        SecaoDoComprovanteDto secao = dto.Formulario.Secoes.Single();
        secao.Itens.Select(static i => i.Ordem).Should().Equal(0);
        secao.Grupos.Select(static g => g.Ordem).Should().Equal(1);
        emitido.IntegridadeConfere().Should().BeTrue();
    }

    [Theory(DisplayName = "O comprovante mostra a resposta que o envio usou, seja qual for a guardada agora para a chamada")]
    [InlineData(true, -5, "COM_VINCULO", "Com vínculo")]
    [InlineData(false, -5, "SEM_VINCULO", "Sem vínculo")]
    [InlineData(true, 5, "COM_VINCULO", "Com vínculo")]
    public async Task Montar_EnvioComResposta_MostraADoEnvio(bool possui, int minutosDoEnvio, string codigo, string rotulo)
    {
        DateTimeOffset consultadaEm = InstanteDoEnvio.AddMinutes(minutosDoEnvio);
        ComprovanteInscricao comprovante = await EmitirAsync(_cenario, null, [], new(possui, consultadaEm));

        ConsultaDeVinculoNoComprovanteDto vinculo = await VinculoAsync(comprovante, new(SeAplica: true, new(!possui, InstanteDoEnvio)));

        (vinculo.Situacao.Codigo, vinculo.Situacao.Rotulo, vinculo.ConsultadaEm).Should().Be((codigo, rotulo, consultadaEm));
    }

    [Theory(DisplayName = "Se o envio não tinha resposta, o comprovante diz que não se verificou, seja qual for o instante da guardada")]
    [InlineData(null)]
    [InlineData(-5)]
    [InlineData(0)]
    [InlineData(5)]
    public async Task Montar_EnvioSemResposta_NaoMostraAGuardada(int? minutosDoEnvio)
    {
        VinculoVerificado? guardada = minutosDoEnvio is { } minutos ? new(true, InstanteDoEnvio.AddMinutes(minutos)) : null;

        ConsultaDeVinculoNoComprovanteDto vinculo = await VinculoAsync(await EmitirAsync(), new(SeAplica: true, guardada));

        (vinculo.Situacao.Codigo, vinculo.Situacao.Rotulo, vinculo.ConsultadaEm)
            .Should().Be(("PENDENTE", "Não verificado até o envio", (DateTimeOffset?)null));
    }

    [Fact(DisplayName = "O documento que aguardava um dado diz isso, sem atribuir a falta às respostas da pessoa")]
    public async Task Montar_DocumentoQuePodeSerExigido_TextoDaConvocacao()
    {
        ComprovanteInscricao comprovante = await EmitirAsync(_cenario, null, [], situacao: "PODE_SER_EXIGIDO");

        (await MontarAsync(new ComprovanteNaPosicao(comprovante, 1, 1))).Formulario.Documentos.Should().ContainSingle()
            .Which.Situacao.Should().Be("Pode ser exigido; faltava um dado para decidir");
    }

    [Fact(DisplayName = "Quando nenhum documento depende do vínculo, o comprovante diz que ele não se aplica")]
    public async Task Montar_VinculoQueNaoSeAplica()
    {
        ConsultaDeVinculoNoComprovanteDto vinculo =
            (await MontarAsync(new ComprovanteNaPosicao(await EmitirAsync(), 1, 1))).ConsultaDeVinculo;

        (vinculo.Situacao.Codigo, vinculo.ConsultadaEm).Should().Be(("NAO_SE_APLICA", (DateTimeOffset?)null));
    }

    private async Task<ConsultaDeVinculoNoComprovanteDto> VinculoAsync(ComprovanteInscricao comprovante, VinculoNaConvocacao vinculo)
    {
        _cenario.Processos.ObterNomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns("PSR 2027");
        return (await new MontadorDoComprovanteDaConvocacao(_cenario.Processos).MontarAsync(
            await PedidoAsync() with { Vinculo = vinculo }, new(comprovante, 1, 1), CancellationToken.None)).ConsultaDeVinculo;
    }

    private static EnvelopeReidratado VersaoSimples() => FormularioDaInscricaoDeTeste.EnvelopeCom(
        new FormularioDaInscricaoDeTeste(Habilitacao, Obrigatorio: true, [DadoDaHabilitacao], ["VERACIDADE"]),
        new FormularioDaInscricaoDeTeste(FormularioDeTeste.CodigoDaInscricao, Obrigatorio: true, [DadoDaInscricao], []));

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Familiares(string? nomeDoPai = null)
    {
        Dictionary<string, JsonElement> dela = new() { [CandidatoComoMembro.DadoParentesco] = JsonSerializer.SerializeToElement(CandidatoComoMembro.ProprioCandidato) };
        Dictionary<string, JsonElement> semDados = [];
        Dictionary<string, JsonElement> doPai = nomeDoPai is null ? [] : new() { [NomeDoFamiliar] = JsonSerializer.SerializeToElement(nomeDoPai) };
        return new() { [Familia] = [new("eu", dela), new("mae", semDados), new("pai", doPai)] };
    }

    // A família é perguntada no formulário da inscrição, o segundo da versão.
    private static EnvelopeReidratado ComFamiliaNaInscricao() => ComFamiliaNoFormulario(FormularioDeTeste.CodigoDaInscricao);

    private static EnvelopeReidratado ComFamiliaNoFormulario(string codigo, params DadoColetado[] outrosCampos)
    {
        EnvelopeReidratado simples = VersaoSimples();
        ConfiguracaoPublicada conforme = simples.Configuracao;
        FormularioProcesso formulario = conforme.Coleta.Formularios.Single(f => f.Codigo.Valor == codigo);
        GrupoColetado familia = GrupoColetadoDeTeste.Agrupando(Familia, 1).NaSecao(FormularioDeTeste.Secao).IncluindoOCandidato().ComOcorrencias(1, null)
            .ComCampos([DadoColetadoDeTeste.Coletando(CandidatoComoMembro.DadoParentesco, 0).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir(), .. outrosCampos])
            .NoFormulario(formulario).Construir();
        ConfiguracaoPublicada comFamilia = ConfiguracaoPublicadaDeTeste.ComColeta(conforme,
            new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(conforme.Coleta.Itens, [familia]), [familia],
                conforme.Coleta.Formularios, conforme.Coleta.TermosExigidos, [], [], null));
        return new(ConfiguracaoPublicadaDeTeste.ComExigencias(comFamilia, [LaudoDeCadaPessoa]), simples.Dados,
            simples.HashDocumento, simples.FusoHorario, null, null, simples.DadosDeCatalogo);
    }

    private Task<FormularioDeUmaConvocacao> PedidoAsync() => PedidoAsync(_cenario);

    private static async Task<FormularioDeUmaConvocacao> PedidoAsync(CenarioDoRascunhoDaConvocacao cenario) =>
        (await cenario.Acesso().ObterFormularioAsync(
            cenario.ProcessoId, new(cenario.ConvocacaoId, Habilitacao), cenario.Usuario, CancellationToken.None)).Value!;

    private Task<ComprovanteDaConvocacaoDto> MontarAsync(ComprovanteNaPosicao posicao) => MontarAsync(posicao, _cenario);

    private static async Task<ComprovanteDaConvocacaoDto> MontarAsync(ComprovanteNaPosicao posicao, CenarioDoRascunhoDaConvocacao cenario)
    {
        cenario.Processos.ObterNomeAsync(cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns("PSR 2027");
        return await new MontadorDoComprovanteDaConvocacao(cenario.Processos)
            .MontarAsync(await PedidoAsync(cenario), posicao, CancellationToken.None);
    }

    private Task<ComprovanteInscricao> EmitirAsync() => EmitirAsync(_cenario, null, []);

    private static async Task<ComprovanteInscricao> EmitirAsync(CenarioDoRascunhoDaConvocacao cenario, string? pessoa,
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, VinculoVerificado? vinculo = null, string situacao = "SATISFEITA")
    {
        FormularioDeUmaConvocacao pedido = await PedidoAsync(cenario);
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(),
            grupos,
            [new AceiteDeTermo(Habilitacao, "VERACIDADE", Guid.CreateVersion7(), new string('a', 64))]);
        DocumentoDoComprovante documento = new(LaudoDeCadaPessoa.DocumentoExigido!.Id, "LAUDO_MEDICO", "Laudo médico", true, situacao, pessoa, null,
            [new ArquivoDoComprovante(new string('b', 64), 2048, "PDF")]);

        return ComprovanteInscricao.EmitirDaConvocacao(cenario.InscricaoId, "000123", InstanteDoEnvio,
            preenchimento, new Dictionary<string, JsonElement>(), [documento],
            new ConvocacaoDoComprovante(pedido.Convocacao.Convocacao.Id, Habilitacao,
                pedido.Convocacao.Convocacao.VersaoConfiguracaoId, new("LI_EP", "Escola pública"), vinculo));
    }

    private static Dictionary<string, JsonElement> Respostas() => new(StringComparer.Ordinal)
    {
        [ConjuntoBasicoDaInscricao.Nome] = JsonSerializer.SerializeToElement("Fernanda Drumond"),
        [DadoDaHabilitacao] = JsonSerializer.SerializeToElement("Pescadora"),
        [DadoDaInscricao] = JsonSerializer.SerializeToElement("Nanda"),
    };
}
