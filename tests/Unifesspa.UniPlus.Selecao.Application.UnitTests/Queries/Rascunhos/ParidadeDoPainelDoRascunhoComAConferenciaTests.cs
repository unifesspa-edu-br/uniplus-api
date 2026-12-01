namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// O painel do rascunho e a conferência da primeira publicação julgam a mesma configuração lida do documento: todos os itens do painel
/// conformes é a conferência sem causa, e cada parte que a leitura recusou aparece nos dois, no mesmo ponteiro e com o mesmo código.
/// </summary>
public sealed class ParidadeDoPainelDoRascunhoComAConferenciaTests
{
    private static readonly InstanteDoComando Instante = new(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero), new DateOnly(2026, 11, 28));

    private readonly CenarioDoRascunho _cenario = new();
    private readonly FakeTimeProvider _relogio = new();
    private bool _catalogoConfigurado;

    private static string DocumentoCom(string identificacao, string outrosBlocos = "") => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { {{identificacao}} }, {{outrosBlocos}} {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    private static string Identificacao(bool comLocalidade = false) =>
        """ "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS", "tipoProcessoCodigo": "SISU", "origemCandidatos": "IMPORTACAO_EXTERNA", "identificadorLegivel": "processo-ficticio-2027" """
        + (comLocalidade ? """, "localidadeCodigoIbge": "1505304" """ : string.Empty);

    private static string[] Pendentes(ConformidadeProcessoSeletivoDto painel) =>
        [.. painel.Itens.Where(static item => !item.Ok).Select(static item => item.Codigo)];

    private static string[] CodigosDasCausas(Result<ConfiguracaoConferida> conferencia) =>
        [.. conferencia.Errors.Select(static causa => causa.Error.Code)];

    private async Task<Julgamento> JulgarAsync(ProcessoSeletivo processo, PrimeiraPublicacaoDoRascunho origem)
    {
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        if (_catalogoConfigurado) servicos.ComCatalogoDeDados(_cenario.DadosDoCandidato);
        ConformidadeProcessoSeletivoDto painel = await servicos.Avaliacao().AvaliarAntesDaPrimeiraPublicacaoAsync(processo, origem, CancellationToken.None);
        EditalDeclarado edital = new(null, null, null, Guid.CreateVersion7(), null);
        Result<AtoEDocumentoConferidos> ato = await servicos.AtoEDocumento().ConferirAsync(processo.Id, edital, NovoAto(), origem, CancellationToken.None);
        ato.IsSuccess.Should().BeTrue(ato.Error?.Message);

        return new(painel, await servicos.Conferencia().ConferirAsync(processo, edital, ato.Value!, origem, CancellationToken.None), origem);
    }

    private async Task<Julgamento> JulgarODocumentoAsync(string documento)
    {
        _cenario.Tipos.ObterAtivoPorCodigoAsync("SISU", Arg.Any<CancellationToken>()).Returns(new TipoProcessoView(Guid.CreateVersion7(), "SISU", "Sistema de Seleção Unificada", null));
        _cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);
        Result<ConfiguracaoDoRascunho> montada = await new ConfiguracaoDoRascunhoAPublicar(_cenario.Leitura, _cenario.UnidadesDoDocumento)
            .MontarAsync(rascunho, Instante, CancellationToken.None);
        montada.IsSuccess.Should().BeTrue(montada.Error?.Message);

        return await JulgarAsync(montada.Value!.Processo, montada.Value.Origem);
    }

    private static void ParidadeDasPartesRecusadas(Julgamento julgamento)
    {
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().NotBeEmpty();
        foreach (ParteRecusada parte in julgamento.Origem.PosicoesNoDocumento.PartesRecusadas)
        {
            julgamento.Painel.Itens.Should().Contain(item => !item.Ok && item.Codigo == $"{parte.Causa.Error.Code}:{parte.Causa.Field}");
            julgamento.Conferencia.Errors.Should().Contain(causa => causa.Field == parte.Causa.Field && causa.Error.Code == parte.Causa.Error.Code);
        }
    }

    private static void TodoConformeSeESoSeSemCausa(Julgamento julgamento)
    {
        julgamento.Painel.Itens.Should().Contain(item => item.Codigo == "nome_do_processo_nao_declarado");
        julgamento.Painel.Itens.All(static item => item.Ok).Should().Be(julgamento.Conferencia.IsSuccess);
    }

    [Fact(DisplayName = "O rascunho completo tem todos os itens conformes e a conferência sem causa")]
    public async Task RascunhoCompleto_TodoConformeESemCausa()
    {
        ProcessoSeletivo conforme = NovoProcessoConforme();
        ProcessoSeletivo nascido = ProcessoSeletivo.NascerNaPrimeiraPublicacao(Guid.CreateVersion7(), conforme.UnidadeAdministradoraOrigemId, conforme.Declaracao());
        PrimeiraPublicacaoDoRascunho origem = new(Instante, OrigemNoDocumento.Identidade, MotivosDeDecisaoDoProcessoDeTeste.Escolha(conforme), conforme.Declaracao().Coleta.OpcoesDosDados);

        Julgamento julgamento = await JulgarAsync(nascido, origem);

        Pendentes(julgamento.Painel).Should().BeEmpty();
        julgamento.Conferencia.IsSuccess.Should().BeTrue(julgamento.Conferencia.Error?.Message);
        TodoConformeSeESoSeSemCausa(julgamento);
    }

    [Fact(DisplayName = "Sem nome, sem tipo de processo, sem unidade e sem origem dos candidatos, o painel tem 4 itens pendentes e a conferência 4 causas da identificação")]
    public async Task IdentificacaoVazia_QuatroItensEQuatroCausas()
    {
        Julgamento julgamento = await JulgarODocumentoAsync(DocumentoCom(string.Empty));

        string[] daIdentificacao = ["nome_do_processo_nao_declarado", "tipo_processo_nao_declarado", "unidade_administradora_nao_declarada", "origem_candidatos_nao_declarada"];
        Pendentes(julgamento.Painel).Where(daIdentificacao.Contains).Should().BeEquivalentTo(daIdentificacao);
        CodigosDasCausas(julgamento.Conferencia).Where(codigo => codigo is ProcessoSeletivoErrorCodes.NomeAusente or ProcessoSeletivoErrorCodes.TipoProcessoAusente
            or ProcessoSeletivoErrorCodes.UnidadeAdministradoraAusente or ProcessoSeletivoErrorCodes.OrigemCandidatosAusente).Should().HaveCount(4);
        TodoConformeSeESoSeSemCausa(julgamento);
    }

    [Fact(DisplayName = "Sem localidade, o item da localidade pende no painel e a conferência traz a causa dela")]
    public async Task SemLocalidade_ItemPendenteECausa()
    {
        Julgamento julgamento = await JulgarODocumentoAsync(DocumentoCom(Identificacao(comLocalidade: false)));

        Pendentes(julgamento.Painel).Should().Contain("localidade_nao_declarada");
        julgamento.Conferencia.Errors.Should().Contain(causa => causa.Error.Code == ProcessoSeletivoErrorCodes.LocalidadeAusente && causa.Field == "/identificacao/localidadeCodigoIbge");
        TodoConformeSeESoSeSemCausa(julgamento);
    }

    [Fact(DisplayName = "A exigência sem faseChave aparece nos dois, no ponteiro da propriedade que falta")]
    public async Task ExigenciaSemFase_AparecemNosDois()
    {
        Julgamento julgamento = await JulgarODocumentoAsync(DocumentoCom(
            Identificacao(), """ "cronograma": { "fases": [ { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" } ] }, "documentosExigidos": { "exigencias": [ { "chave": "a" } ] }, """));

        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == "/documentosExigidos/exigencias/0/faseChave");
        ParidadeDasPartesRecusadas(julgamento);
        TodoConformeSeESoSeSemCausa(julgamento);
    }

    [Fact(DisplayName = "O modelo citado que não foi confirmado aparece nos dois, no ponteiro do modelo")]
    public async Task ModeloNaoConfirmado_AparecemNosDois()
    {
        ModeloDeDocumento pendente = ModeloDeDocumento.IniciarPendente(Guid.CreateVersion7(), "Declaração", "ODT", _relogio, TimeSpan.FromMinutes(15)).Value!;
        _cenario.Modelos.ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([pendente]);

        Julgamento julgamento = await JulgarODocumentoAsync(DocumentoCom(
            Identificacao(),
            $$""" "cronograma": { "fases": [ { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" } ] }, "documentosExigidos": { "exigencias": [ { "chave": "a", "faseChave": "inscricao", "modeloId": "{{pendente.Id}}" } ] }, """));

        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == "/documentosExigidos/exigencias/0/modeloId");
        ParidadeDasPartesRecusadas(julgamento);
        TodoConformeSeESoSeSemCausa(julgamento);
    }

    [Fact(DisplayName = "A unidade do documento diferente da unidade da linha, quando a leitura a recusa, aparece nos dois no mesmo ponteiro")]
    public async Task UnidadeDoDocumentoDiferenteDaLinha_QuandoRecusada_AparecemNosDois()
    {
        RascunhoDeProcessoSeletivo daLinha = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Cga, DocumentoCom(Identificacao()));
        Result<ConfiguracaoDoRascunho> montada = await new ConfiguracaoDoRascunhoAPublicar(_cenario.Leitura, _cenario.UnidadesDoDocumento)
            .MontarAsync(daLinha, Instante, CancellationToken.None);

        Julgamento julgamento = await JulgarAsync(montada.Value!.Processo, montada.Value.Origem);

        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().Contain(parte =>
            parte.Causa.Field == "/identificacao/unidadeAdministradoraCodigo" && parte.Causa.Error.Code == ProcessoSeletivoErrorCodes.UnidadeAdministradoraNaoEncontrada);
        ParidadeDasPartesRecusadas(julgamento);
        TodoConformeSeESoSeSemCausa(julgamento);
    }

    [Fact(DisplayName = "A parte recusada do cadastro de reserva aparece nos dois, no ponteiro do campo, e o painel a mostra na dimensão do cadastro de reserva")]
    public async Task ParteRecusadaNoCadastroDeReserva_AparecemNosDois()
    {
        Julgamento julgamento = await JulgarODocumentoAsync(DocumentoCom(
            Identificacao(), """ "cadastroDeReserva": [ { "numeroDaChamada": 1, "pessoasDaReservaPorVaga": 2 } ], """));

        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == "/cadastroDeReserva/0/participacaoDaReserva");
        ParidadeDasPartesRecusadas(julgamento);
        julgamento.Painel.Itens.Should().Contain(item => !item.Ok && item.Codigo.EndsWith(":/cadastroDeReserva/0/participacaoDaReserva", StringComparison.Ordinal)
            && item.Dimensao == DimensaoConformidade.CadastroDeReserva);
        TodoConformeSeESoSeSemCausa(julgamento);
    }

    private static string[] CausasDasOpcoes(IEnumerable<FieldError> causas) =>
        [.. causas.Where(static causa => causa.Field?.StartsWith("/coleta/opcoesDosDados", StringComparison.Ordinal) == true)
            .Select(static causa => $"{causa.Error.Code}:{causa.Field}")];

    private static void CompararOpcoes(Julgamento julgamento, IReadOnlyList<FieldError> diagnostico, string[] ordemDoDiagnostico)
    {
        string[] conferencia = CausasDasOpcoes(julgamento.Conferencia.Errors);
        string[] painel = [.. Pendentes(julgamento.Painel).Where(static codigo => codigo.Contains(":/coleta/opcoesDosDados", StringComparison.Ordinal))];
        string[] causasDoDiagnostico = CausasDasOpcoes(diagnostico);

        conferencia.Should().NotBeEmpty();
        causasDoDiagnostico.Should().BeEquivalentTo(conferencia);
        causasDoDiagnostico.Should().Equal(ordemDoDiagnostico);
        painel.Should().Equal(conferencia);
    }

    [Fact(DisplayName = "Opções inválidas têm paridade de causas e ordem no painel, conferência e diagnóstico")]
    public async Task OpcoesInvalidas_DiagnosticoPainelEConferenciaTrazemMesmasCausas()
    {
        string documento = DocumentoCom(Identificacao(),
            """ "coleta": { "opcoesDosDados": [{ "dadoCodigo": "EDICOES_DO_ENEM", "opcoes": [{ "codigo": "24", "rotulo": "Edição" }, { "codigo": "24", "rotulo": "Edição" }], "quantidadeMaximaDeEscolhas": 3 }] }, """);
        Julgamento julgamento = await JulgarODocumentoAsync(documento);
        IReadOnlyList<FieldError> diagnostico = await _cenario.DiagnosticarOSalvamentoAsync(documento);

        CompararOpcoes(julgamento, diagnostico,
        [
            "OpcoesDoDado.OrigemDasOpcoesIncompativel:/coleta/opcoesDosDados/0/dadoCodigo",
            "EdicoesDoEnem.ConfiguracaoNaoPermitida:/coleta/opcoesDosDados/0/dadoCodigo",
            "EdicoesDoEnem.AnoDaEdicaoInvalido:/coleta/opcoesDosDados/0/opcoes/0/codigo",
            "EdicoesDoEnem.AnoDaEdicaoInvalido:/coleta/opcoesDosDados/0/opcoes/1/codigo",
            "OpcoesDoDado.CodigoRepetido:/coleta/opcoesDosDados/0/opcoes/1/codigo",
            "OpcoesDoDado.QuantidadeMaximaMaiorQueOpcoes:/coleta/opcoesDosDados/0/quantidadeMaximaDeEscolhas",
        ]);
    }

    [Fact(DisplayName = "Opções vazias antes da máxima inválida preservam a ordem própria de cada apresentação")]
    public async Task OpcoesVaziasAntesDaMaximaInvalida_CausasSeguemOrdemDeCadaApresentacao()
    {
        ConfigurarDadoParaOpcoes();
        string documento = DocumentoCom(Identificacao(),
            """ "cronograma": { "fases": [{ "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" }] }, "formularios": [{ "codigo": "INSCRICAO", "obrigatorio": true, "faseChave": "inscricao", "titulo": "Inscrição", "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "2027-03-10T00:00:00Z", "consequenciaDaFaltaDeEnvio": "ELIMINA_DO_PROCESSO", "paginas": [{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "titulo": "Dados" }, { "codigo": "REVISAO", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }], "itens": [{ "codigoDoDado": "EDICOES_DO_ENEM", "paginaCodigo": "DADOS", "ordem": 0, "rotulo": "Edições", "obrigatoriedade": { "tipo": "SEMPRE" } }] }], "coleta": { "opcoesDosDados": [{ "dadoCodigo": "EDICOES_DO_ENEM", "opcoes": [], "quantidadeMaximaDeEscolhas": 0 }] }, """);
        Julgamento julgamento = await JulgarODocumentoAsync(documento);
        IReadOnlyList<FieldError> diagnostico = await _cenario.DiagnosticarOSalvamentoAsync(documento);

        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        CompararOpcoes(julgamento, diagnostico, OrdemDoDiagnosticoComOpcoesVazias());
        CausasDasOpcoes(julgamento.Conferencia.Errors).Should().Equal(
            "OpcoesDoDado.QuantidadeMaximaInvalida:/coleta/opcoesDosDados/0/quantidadeMaximaDeEscolhas",
            "EdicoesDoEnem.ConfiguracaoNaoPermitida:/coleta/opcoesDosDados/0/dadoCodigo",
            "OpcoesDoDado.ConfiguracaoIncompleta:/coleta/opcoesDosDados/0/opcoes");
    }

    [Fact]
    public async Task OpcoesAusentes_DiagnosticoPainelEConferenciaTrazemCadaPropriedade()
    {
        ConfigurarDadoParaOpcoes();
        string documento = DocumentoCom(Identificacao(),
            """ "cronograma": { "fases": [{ "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" }] }, "formularios": [{ "codigo": "INSCRICAO", "obrigatorio": true, "faseChave": "inscricao", "titulo": "Inscrição", "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "2027-03-10T00:00:00Z", "consequenciaDaFaltaDeEnvio": "ELIMINA_DO_PROCESSO", "paginas": [{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "titulo": "Dados" }, { "codigo": "REVISAO", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }], "itens": [{ "codigoDoDado": "EDICOES_DO_ENEM", "paginaCodigo": "DADOS", "ordem": 0, "rotulo": "Edições", "obrigatoriedade": { "tipo": "SEMPRE" } }] }], """);
        Julgamento julgamento = await JulgarODocumentoAsync(documento);
        IReadOnlyList<FieldError> diagnostico = await _cenario.DiagnosticarOSalvamentoAsync(documento);

        CompararOpcoes(julgamento, diagnostico,
        [
            "OpcoesDoDado.ConfiguracaoIncompleta:/coleta/opcoesDosDados",
            "OpcoesDoDado.ConfiguracaoIncompleta:/coleta/opcoesDosDados",
        ]);
        ConferirMensagensDeOpcoesAusentes(julgamento.Conferencia.Errors);
        ConferirMensagensDeOpcoesAusentes(diagnostico);
    }

    private static void ConferirMensagensDeOpcoesAusentes(IEnumerable<FieldError> causas)
    {
        causas.Where(static causa => causa.Error.Code == "OpcoesDoDado.ConfiguracaoIncompleta")
            .Select(static causa => causa.Error.Message).Should().Equal(
                "Para o dado Nome legível do dado, preencha as opções.",
                "Para o dado Nome legível do dado, preencha a quantidade máxima de escolhas.");
    }

    private static string[] OrdemDoDiagnosticoComOpcoesVazias() =>
    [
        "EdicoesDoEnem.ConfiguracaoNaoPermitida:/coleta/opcoesDosDados/0/dadoCodigo",
        "OpcoesDoDado.ConfiguracaoIncompleta:/coleta/opcoesDosDados/0/opcoes",
        "OpcoesDoDado.QuantidadeMaximaInvalida:/coleta/opcoesDosDados/0/quantidadeMaximaDeEscolhas",
    ];

    [Fact]
    public async Task OfertaDeAtendimentoVazia_PainelDiagnosticoEConferenciaApontamPendencia()
    {
        ConfigurarDadoParaOpcoes("CONDICAO_ATENDIMENTO");
        string documento = DocumentoCom(Identificacao(),
            """ "cronograma": { "fases": [{ "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" }] }, "formularios": [{ "codigo": "INSCRICAO", "obrigatorio": true, "faseChave": "inscricao", "titulo": "Inscrição", "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "2027-03-10T00:00:00Z", "consequenciaDaFaltaDeEnvio": "ELIMINA_DO_PROCESSO", "paginas": [{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "titulo": "Dados" }, { "codigo": "REVISAO", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }], "itens": [{ "codigoDoDado": "CONDICAO_ATENDIMENTO", "paginaCodigo": "DADOS", "ordem": 0, "rotulo": "Condição", "obrigatoriedade": { "tipo": "SEMPRE" } }] }], """);
        Julgamento julgamento = await JulgarODocumentoAsync(documento);
        IReadOnlyList<FieldError> diagnostico = await _cenario.DiagnosticarOSalvamentoAsync(documento);

        const string codigo = "ProcessoSeletivo.DadoColetadoSemValoresOfertados";
        Pendentes(julgamento.Painel).Should().Contain("dado_coletavel_sem_valores_ofertados");
        julgamento.Conferencia.Errors.Should().ContainSingle(causa => causa.Error.Code == codigo);
        diagnostico.Should().ContainSingle(causa => causa.Error.Code == codigo && causa.Field == "/formularios");
    }

    private void ConfigurarDadoParaOpcoes(string codigo = "EDICOES_DO_ENEM")
    {
        DadoCandidatoView dado = new(Guid.CreateVersion7(), codigo, "Nome legível do dado", "Descrição do dado.",
            CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
            CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), null, "INSCRICAO", $"CAMPO_FORMULARIO:{codigo}", null,
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso), Ativo: true,
            ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")),
            HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
            FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true);
        _cenario.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns([dado]);
        _catalogoConfigurado = true;
    }

    private sealed record Julgamento(ConformidadeProcessoSeletivoDto Painel, Result<ConfiguracaoConferida> Conferencia, PrimeiraPublicacaoDoRascunho Origem);
}
