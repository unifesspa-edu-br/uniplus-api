namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A banca pede o CPF completo da pessoa candidata: quem não pode abrir o cadastro recebe a recusa da consulta dele, a permissão de revelar é
/// decidida e registrada antes de ler a resposta, e o número só sai na resposta permitida.
/// </summary>
public sealed class RevelarCpfDoCadastroQueryHandlerTests
{
    private const string CpfFormatado = "699.598.363-71";
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];
    private static readonly PermissaoSelecao[] DeQuemRevela = [.. DeQuemAvalia, PermissaoSelecao.DadosIdentificadoresRevelar];
    private static readonly string Consultar = PermissaoSelecao.AvaliacoesConsultar.Codigo;
    private static readonly string Revelar = PermissaoSelecao.DadosIdentificadoresRevelar.Codigo;

    [Theory(DisplayName = "Quem avalia o cadastro e pode revelar recebe o CPF completo, sem permissão sobre as inscrições nem sobre os identificadores")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task ComAPermissaoDeRevelar_DevolveOCpf(TipoDeBanca tipo)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela, tipo);

        CampoReveladoDto cpf = (await cenario.RevelarCpfAsync(ReceberComCpf(cenario).Avaliacao.Id)).Value!;

        cpf.Should().Be(new CampoReveladoDto("CPF", CpfFormatado));
        cpf.ToString().Should().Be(nameof(CampoReveladoDto));
    }

    [Fact(DisplayName = "A permissão de revelar é decidida sobre a mesma avaliação da consulta, na unidade do ato autorizado, com o código do dado")]
    public async Task Decisao_UsaOMesmoRecursoDaConsulta()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela);
        CadastroRecebido cadastro = ReceberComCpf(cenario);

        await cenario.RevelarCpfAsync(cadastro.Avaliacao.Id);

        (string Permissao, ResourceContext Recurso)[] exigidas = Exigidas(cenario);
        exigidas.Select(static exigida => exigida.Permissao).Should().Equal(Consultar, Revelar);
        ResourceContext daRevelacao = exigidas[1].Recurso;
        daRevelacao.Should().Be(exigidas[0].Recurso.ComCampo("CPF", ocorrencia: null).Value);
        (daRevelacao.UnidadeProprietariaId, daRevelacao.InscricaoId, daRevelacao.DadoCodigo).Should().Be(
            ((Guid?)cenario.Ato.Fase.UnidadeId, (Guid?)cadastro.Encaminhamento.InscricaoId, "CPF"));
    }

    [Fact(DisplayName = "Só o CPF da pessoa candidata é lido, dos envios que o cadastro mostra, depois de decidida a permissão")]
    public async Task Leitura_SoDoCpfDaPessoaCandidataDepoisDaDecisao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela);
        cenario.Processo.ComFamiliar("mae", "MAE", "Pessoa da família", PersonasDeTeste.KevinCarvalho.Valor);
        CadastroRecebido cadastro = ReceberComCpf(cenario);
        List<string> ordem = [];
        cenario.Verificador.WhenForAnyArgs(static v => v.ExigirAsync(default!, default, default))
            .Do(chamada => ordem.Add(chamada.Arg<PermissionRequirement>().Permissao));
        cenario.Processo.Respostas.WhenForAnyArgs(static r => r.LerDosEnviosAsync(default!, default!, default)).Do(_ => ordem.Add("respostas"));

        Result<CampoReveladoDto> resultado = await cenario.RevelarCpfAsync(cadastro.Avaliacao.Id);

        resultado.Value!.Valor.Should().Be(CpfFormatado);
        ordem.Should().Equal(Consultar, Revelar, "respostas");
        ConferirOQueFoiLido(cenario);
    }

    private static void ConferirOQueFoiLido(CenarioDaConsultaDosCadastros cenario)
    {
        object?[] leitura = cenario.Processo.Respostas.ReceivedCalls().Should().ContainSingle().Subject.GetArguments();
        ((IReadOnlyCollection<RespostasDeEnvios>)leitura[0]!).Single().PreenchimentoIds.Should().Contain(cenario.EnvioDaInscricao);
        RespostasPedidas pedidas = (RespostasPedidas)leitura[1]!;
        pedidas.Dados.Should().Equal("CPF");
        pedidas.SubitensPorGrupo.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem a permissão de revelar, a recusa é a do campo inexistente, a decisão é registrada e nenhuma resposta é lida")]
    public async Task SemAPermissaoDeRevelar_RecusaSemLer()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemAvalia);

        Result<CampoReveladoDto> resultado = await cenario.RevelarCpfAsync(ReceberComCpf(cenario).Avaliacao.Id);

        resultado.Error.Should().Be(ErrosDoCampoDaInscricao.NaoEncontrado);
        Exigidas(cenario).Select(static exigida => exigida.Permissao).Should().Equal(Consultar, Revelar);
        ConferirQueNadaFoiLido(cenario);
    }

    public static TheoryData<ResultadoDoAcesso> RecusasComErroProprio =>
        new() { ResultadoDoAcesso.IdentidadeIncompleta, ResultadoDoAcesso.Impedido, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente };

    [Theory(DisplayName = "A identidade incompleta, o impedimento e o termo pendente respondem pelo que são")]
    [MemberData(nameof(RecusasComErroProprio))]
    public async Task RecusaQueNaoEFaltaDePermissao_RespondeOProprioErro(ResultadoDoAcesso acesso)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela);
        CadastroRecebido cadastro = ReceberComCpf(cenario);
        cenario.Verificador.Configure().ExigirAsync(Arg.Is<PermissionRequirement>(static r => r.Permissao == Revelar),
            Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(acesso);

        Result<CampoReveladoDto> resultado = await cenario.RevelarCpfAsync(cadastro.Avaliacao.Id);

        DomainError esperado = RecusaDoAcesso.Para(acesso, AcessoAoProcesso.Recusa(acesso));
        resultado.Error.Should().Be(esperado).And.NotBe(ErrosDoCampoDaInscricao.NaoEncontrado);
        ConferirQueNadaFoiLido(cenario);
    }

    [Fact(DisplayName = "A falha ao registrar a decisão interrompe a revelação sem ler a resposta")]
    public async Task FalhaDoRegistro_NaoLe()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela);
        CadastroRecebido cadastro = ReceberComCpf(cenario);
        cenario.Verificador.WhenForAnyArgs(static v => v.ExigirAsync(default!, default, default)).Do(static chamada =>
        {
            if (chamada.Arg<PermissionRequirement>().Permissao == Revelar) throw new RegistroDeAcessoNaoGravadoException();
        });

        await FluentActions.Awaiting(() => cenario.RevelarCpfAsync(cadastro.Avaliacao.Id)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        ConferirQueNadaFoiLido(cenario);
    }

    [Theory(DisplayName = "Quem não pode abrir o cadastro recebe a mesma recusa da consulta, sem que a permissão de revelar seja decidida")]
    [InlineData("disponível")]
    [InlineData("de outra pessoa")]
    [InlineData("inexistente")]
    [InlineData("sem a permissão de consultar")]
    [InlineData("sem designação em exercício")]
    public async Task SemAcessoAoCadastro_MesmaRecusaDaConsulta(string situacao)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(situacao == "sem a permissão de consultar"
            ? [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.DadosIdentificadoresRevelar] : DeQuemRevela);
        Guid cadastro = CadastroNaSituacao(cenario, situacao);

        await ConferirMesmaRecusaDaConsultaAsync(cenario, cadastro);
    }

    [Fact(DisplayName = "Na banca que decide por votação, quem a compõe e pode revelar recebe o CPF sem assumir o cadastro")]
    public async Task BancaQueDecidePorVotacao_QuemACompoeRevelaSemAssumir()
    {
        CenarioDaConsultaDosCadastros cenario = QueVota(DeQuemRevela);
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Cpf, PersonasDeTeste.FernandaDrumond.Valor);

        CampoReveladoDto cpf = (await cenario.RevelarCpfAsync(cenario.Receber(cenario.Publicar()).Avaliacao.Id)).Value!;

        cpf.Should().Be(new CampoReveladoDto("CPF", CpfFormatado));
    }

    [Fact(DisplayName = "Na banca que decide por votação, sem consultar a avaliação a revelação recebe a mesma recusa da consulta")]
    public async Task BancaQueDecidePorVotacao_SemConsultar_MesmaRecusaDaConsulta()
    {
        CenarioDaConsultaDosCadastros cenario = QueVota([PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.DadosIdentificadoresRevelar]);

        await ConferirMesmaRecusaDaConsultaAsync(cenario, ReceberComCpf(cenario).Avaliacao.Id);
    }

    [Fact(DisplayName = "Na banca que decide por votação, sem a permissão de revelar a recusa é a do campo inexistente, com a decisão registrada e nada lido")]
    public async Task BancaQueDecidePorVotacao_SemAPermissaoDeRevelar_RecusaSemLer()
    {
        CenarioDaConsultaDosCadastros cenario = QueVota(DeQuemAvalia);
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Cpf, PersonasDeTeste.FernandaDrumond.Valor);

        Result<CampoReveladoDto> resultado = await cenario.RevelarCpfAsync(cenario.Receber(cenario.Publicar()).Avaliacao.Id);

        resultado.Error.Should().Be(ErrosDoCampoDaInscricao.NaoEncontrado);
        Exigidas(cenario).Select(static exigida => exigida.Permissao).Should().Equal(Consultar, Revelar);
        ConferirQueNadaFoiLido(cenario);
    }

    [Theory(DisplayName = "Na banca de heteroidentificação ou biopsicossocial que decide por votação, o cadastro aberto não leva o CPF nem os dados da família, e diz se a pessoa pode revelar")]
    [InlineData(TipoDeBanca.Heteroidentificacao, true)]
    [InlineData(TipoDeBanca.Heteroidentificacao, false)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, true)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, false)]
    public async Task CadastroAberto_BancaQueVota_SemCpfNemDadosDaFamilia(TipoDeBanca tipo, bool pode)
    {
        const string NomeDoFamiliar = "Parente de Teste";
        CenarioDaConsultaDosCadastros cenario = QueVota(pode ? DeQuemRevela : DeQuemAvalia, tipo);
        cenario.Processo.ComFamiliar("mae", "MAE", NomeDoFamiliar, PersonasDeTeste.KevinCarvalho.Valor)
            .Responder(CenarioDosDadosAnalisados.Cpf, PersonasDeTeste.FernandaDrumond.Valor);
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.PorMembro(
            CenarioDosDadosAnalisados.Familia, cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cenario.Receber(cenario.Publicar()).Avaliacao.Id)).Value!;

        PessoaDoItemDto familiar = aberto.Itens.Should().ContainSingle().Subject.Pessoa!;
        (familiar.Nome, familiar.Cpf, aberto.Cpf, aberto.PodeRevelarCpf).Should().Be((null, null, null, pode));
        JsonSerializer.Serialize(aberto, JsonSerializerOptions.Web).Should().NotContain(NomeDoFamiliar)
            .And.NotContain(PersonasDeTeste.KevinCarvalho.Valor).And.NotContain(PersonasDeTeste.FernandaDrumond.Valor);
    }

    private static CenarioDaConsultaDosCadastros QueVota(
        PermissaoSelecao[] permissoes, TipoDeBanca tipo = TipoDeBanca.Heteroidentificacao) =>
        new(BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo, modo: ModoDeDeliberacao.ColegiadaComVotacao), permissoes);

    private static Guid CadastroNaSituacao(CenarioDaConsultaDosCadastros cenario, string situacao)
    {
        CadastroRecebido daPessoa = ReceberComCpf(cenario);
        if (situacao == "sem designação em exercício") cenario.Designacao = null;
        Guid versao = daPessoa.Encaminhamento.VersaoConfiguracaoId;
        return situacao switch
        {
            "disponível" => cenario.Receber(versao).Avaliacao.Id,
            "de outra pessoa" => cenario.Receber(versao, cenario.Designar(new("emissor-de-teste", "outra"))).Avaliacao.Id,
            "inexistente" => Guid.CreateVersion7(),
            _ => daPessoa.Avaliacao.Id,
        };
    }

    private static async Task ConferirMesmaRecusaDaConsultaAsync(CenarioDaConsultaDosCadastros cenario, Guid cadastro)
    {
        Result<CampoReveladoDto> revelacao = await cenario.RevelarCpfAsync(cadastro);

        revelacao.Error.Should().NotBeNull();
        Exigidas(cenario).Select(static exigida => exigida.Permissao).Should().NotContain(Revelar);
        ConferirQueNadaFoiLido(cenario);
        Result<CadastroAbertoDto> consulta = await cenario.AbrirAsync(cadastro);
        revelacao.Error.Should().Be(consulta.Error);
    }

    [Theory(DisplayName = "O CPF não informado e o que não é válido respondem como o campo inexistente, sem log de revelação")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("11111111111")]
    public async Task SemCpfNaResposta_CampoNaoEncontrado(string? respondido)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela);
        if (respondido is not null) cenario.Processo.Responder(CenarioDosDadosAnalisados.Cpf, respondido);
        LoggerCapturadoDeTeste<RevelarCpfDoCadastroQuery> log = new();

        Result<CampoReveladoDto> resultado = await cenario.RevelarCpfAsync(
            cenario.Receber(cenario.Publicar(), cenario.Designacao).Avaliacao.Id, log);

        resultado.Error.Should().Be(ErrosDoCampoDaInscricao.NaoEncontrado);
        log.Registros.Should().BeEmpty();
    }

    [Fact(DisplayName = "O log diz quem pediu e de qual cadastro, sem o número")]
    public async Task Log_SemONumero()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela);
        CadastroRecebido cadastro = ReceberComCpf(cenario);
        LoggerCapturadoDeTeste<RevelarCpfDoCadastroQuery> log = new();

        await cenario.RevelarCpfAsync(cadastro.Avaliacao.Id, log);

        RegistroDeLog registro = log.Registros.Should().ContainSingle().Subject;
        registro.Mensagem.Should().Contain(cadastro.Avaliacao.Id.ToString()).And.Contain(CenarioDaConsultaDosCadastros.Pessoa.ContaId)
            .And.NotContain(CpfFormatado).And.NotContain(PersonasDeTeste.FernandaDrumond.Valor);
        registro.Propriedades.Values.Should().NotContain(CpfFormatado).And.NotContain(PersonasDeTeste.FernandaDrumond.Valor);
    }

    [Theory(DisplayName = "O cadastro aberto diz se a pessoa pode revelar o CPF, sem registrar a pergunta")]
    [InlineData(TipoDeBanca.Heteroidentificacao, true)]
    [InlineData(TipoDeBanca.Heteroidentificacao, false)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, true)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, false)]
    public async Task CadastroAberto_BancaQueNaoRecebeOCpf_DizSePodeRevelar(TipoDeBanca tipo, bool pode)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(pode ? DeQuemRevela : DeQuemAvalia, tipo);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(ReceberComCpf(cenario).Avaliacao.Id)).Value!;

        JsonSerializer.SerializeToElement(aberto, JsonSerializerOptions.Web).GetProperty("podeRevelarCpf").GetBoolean().Should().Be(pode);
        Exigidas(cenario).Select(static exigida => exigida.Permissao).Should().NotContain(Revelar);
    }

    [Fact(DisplayName = "Na análise documental, que já recebe o CPF, o cadastro aberto não oferece a revelação")]
    public async Task CadastroAberto_AnaliseDocumental_NaoOfereceARevelacao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(DeQuemRevela, TipoDeBanca.AnaliseDocumental);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(ReceberComCpf(cenario).Avaliacao.Id)).Value!;

        aberto.Cpf.Should().Be(PersonasDeTeste.FernandaDrumond.Valor, "o campo do cadastro leva o CPF só com os dígitos");
        JsonSerializer.SerializeToElement(aberto, JsonSerializerOptions.Web).TryGetProperty("podeRevelarCpf", out _).Should().BeFalse();
    }

    private static CenarioDaConsultaDosCadastros Cenario(PermissaoSelecao[] permissoes, TipoDeBanca tipo = TipoDeBanca.Heteroidentificacao) =>
        new(BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo), permissoes);

    private static CadastroRecebido ReceberComCpf(CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Cpf, PersonasDeTeste.FernandaDrumond.Valor);
        return cenario.Receber(cenario.Publicar(), cenario.Designacao);
    }

    /// <summary>As permissões decididas com registro, na ordem.</summary>
    private static (string Permissao, ResourceContext Recurso)[] Exigidas(CenarioDaConsultaDosCadastros cenario) =>
        [.. cenario.Verificador.ReceivedCalls()
            .Where(static chamada => chamada.GetMethodInfo().Name == nameof(IVerificadorDeAcesso.ExigirAsync)).Select(static chamada => chamada.GetArguments())
            .Select(static argumentos => (((PermissionRequirement)argumentos[0]!).Permissao, (ResourceContext)argumentos[1]!))];

    private static void ConferirQueNadaFoiLido(CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Processo.Respostas.ReceivedCalls().Should().BeEmpty();
        cenario.Envios.ReceivedCalls().Should().BeEmpty();
    }
}
