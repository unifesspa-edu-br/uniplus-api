namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ConsultaDosImpedimentosDaPublicacaoTests
{
    private readonly CenarioDosImpedimentosDaPublicacao _cenario = new();

    [Fact(DisplayName = "O documento atual sem arquivos assinados impede a publicação")]
    public async Task Consultar_TudoEmOrdem_ListaVazia()
    {
        DocumentoDoResultado documento = await _cenario.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.Pronto);

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        resposta.Exigencia.Codigo.Should().Be("CALCULO_EXIGIDO");
        resposta.Causas.Should().BeEmpty();
        resposta.CalculoId.Should().Be(_cenario.Classificacao.Calculo.Id);
        Documento(resposta).Should().Be((documento.Id, "PRONTO", true));
        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado);
        resposta.ConferidoEm.Should().Be(CenarioDoCalculoNaPublicacao.Encerradas);
    }

    public enum Situacao
    {
        EmOrdem,
        SemCalculo,
        EditalMudouDepoisDoCalculo,
        DadosMudaramDepoisDoCalculo,
        InscricoesReabertas,
        ParadoNumEmpate,
        FusoQueNaoSeResolve,
        SemOrdemDeOcupacao,
        ClassificacaoImportada,
    }

    [Theory(DisplayName = "A consulta diz do cálculo as mesmas causas, com a mesma mensagem, pelas quais a publicação recusaria")]
    [InlineData(Situacao.EmOrdem)]
    [InlineData(Situacao.SemCalculo, PublicacaoDoResultadoErrorCodes.CalculoAusente)]
    [InlineData(Situacao.EditalMudouDepoisDoCalculo, PublicacaoDoResultadoErrorCodes.CalculoDesatualizado)]
    [InlineData(Situacao.DadosMudaramDepoisDoCalculo, PublicacaoDoResultadoErrorCodes.CalculoDesatualizado)]
    [InlineData(Situacao.InscricoesReabertas, PublicacaoDoResultadoErrorCodes.CalculoDesatualizado)]
    [InlineData(Situacao.ParadoNumEmpate, PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim)]
    [InlineData(Situacao.FusoQueNaoSeResolve, "uniplus.teste.fuso")]
    [InlineData(Situacao.SemOrdemDeOcupacao, PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado)]
    [InlineData(Situacao.ClassificacaoImportada)]
    public async Task Consultar_CadaSituacao_MesmasCausasDaPublicacao(Situacao situacao, string? primeira = null)
    {
        await _cenario.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Preparar(situacao);

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        DomainError[] daPublicacao = await _cenario.RecusasDoCalculoNaPublicacaoAsync();
        daPublicacao.Select(static erro => erro.Code).FirstOrDefault().Should().Be(primeira);
        if (situacao == Situacao.EmOrdem)
            daPublicacao = [.. daPublicacao, new(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado,
                "Faltam os arquivos assinados de 2 das 2 partes das listas.")];
        resposta.ImpedimentosDaPrimeiraPublicacao!.Select(static causa => (causa.Codigo, causa.Mensagem)).Should()
            .Equal(daPublicacao.Select(static erro => (erro.Code, erro.Message)));
    }

    private void Preparar(Situacao situacao)
    {
        CenarioDoCalculoNaPublicacao publicacao = _cenario.Publicacao;
        Action? preparar = situacao switch
        {
            Situacao.SemCalculo => publicacao.SemCalculo,
            Situacao.EditalMudouDepoisDoCalculo => () => publicacao.ComUltimo(publicacao.Ultimo with { VersaoConfiguracaoId = Guid.CreateVersion7() }),
            Situacao.DadosMudaramDepoisDoCalculo => () => publicacao.ComUltimo(publicacao.Ultimo with { ResumoDasEntradas = new string('f', 64) }),
            Situacao.InscricoesReabertas => () => publicacao.Instante = CenarioDoCalculoNaPublicacao.EmAndamento,
            Situacao.ParadoNumEmpate => () => publicacao.ComUltimo(publicacao.Ultimo with { Situacao = SituacaoDoCalculo.InterrompidoPorEmpate }),
            Situacao.FusoQueNaoSeResolve => () => publicacao.ComFuso(Result<TimeZoneInfo>.Failure(new("uniplus.teste.fuso", "Fuso não encontrado."))),
            Situacao.SemOrdemDeOcupacao => () => publicacao.Vagas = CenarioDoCalculoNaPublicacao.SemOrdemDeOcupacao,
            Situacao.ClassificacaoImportada => () => publicacao.Avaliacao = ProcessosDeTeste.Importada,
            _ => null,
        };
        preparar?.Invoke();
    }

    [Fact(DisplayName = "Do cálculo desatualizado, o documento pronto não é atual, e a consulta ainda diz qual é o último cálculo")]
    public async Task Consultar_CalculoDesatualizado_DocumentoProntoNaoEAtual()
    {
        await _cenario.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Preparar(Situacao.DadosMudaramDepoisDoCalculo);
        _cenario.Classificacao.Calculos.ClearReceivedCalls();
        _cenario.Classificacao.SemPareceres();

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado, PublicacaoDoResultadoErrorCodes.InscricoesSemParecer);
        resposta.Documento!.Atual.Should().BeFalse();
        resposta.CalculoId.Should().Be(_cenario.Classificacao.Calculo.Id);
        await _cenario.Classificacao.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default);
    }

    [Theory(DisplayName = "Com o cálculo em ordem, cada situação do documento diz se falta gerá-lo ou se ele ficou desatualizado")]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, "EM_GERACAO", PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou, "FALHOU", PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado, "DESCARTADO", PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido, "SUBSTITUIDO", PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    public async Task Consultar_DocumentoForaDePronto_DizOQueFalta(SituacaoDoDocumentoDoResultado situacao, string codigo, string impedimento)
    {
        DocumentoDoResultado documento = await _cenario.ComDocumentoAsync(situacao);

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        Documento(resposta).Should().Be((documento.Id, codigo, null));
        Codigos(resposta).Should().Equal(impedimento);
    }

    [Fact(DisplayName = "Sem documento pedido, o impedimento é a falta dele")]
    public async Task Consultar_SemDocumento_DizQueFalta()
    {
        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        resposta.Documento.Should().BeNull();
        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    [Fact(DisplayName = "A geração que passou do prazo aparece como falha no instante da consulta")]
    public async Task Consultar_GeracaoForaDoPrazo_Falhou()
    {
        DocumentoDoResultado documento = await _cenario.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.EmGeracao);
        DateTimeOffset depoisDoPrazo = documento.PrazoAte.AddSeconds(1);

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync(depoisDoPrazo);

        Documento(resposta).Should().Be((documento.Id, "FALHOU", null));
        resposta.ConferidoEm.Should().Be(depoisDoPrazo);
    }

    [Fact(DisplayName = "O documento pronto de um cálculo que não é mais o último está desatualizado, mesmo com o último em ordem")]
    public async Task Consultar_DocumentoDeOutroCalculo_Desatualizado()
    {
        await _cenario.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.Pronto);
        _cenario.Classificacao.Calculando(DocumentoDeTeste.Vagas(1, new Linha("AC", 1)), Pessoa(Leandro, ComNota(700m)).Escolhendo(DocumentoDeTeste.CursoA));

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        resposta.Documento!.Atual.Should().BeFalse();
        resposta.CalculoId.Should().Be(_cenario.Classificacao.Calculo.Id);
    }

    // O cálculo tem de ser grande para os dois anexos passarem do máximo de arquivos de um ato.
    [Fact(DisplayName = "Do cálculo em ordem, a falta de parecer, os arquivos demais e a falta do documento saem juntos, nessa ordem")]
    public async Task Consultar_TudoOQueFaltaNoCalculoEmOrdem_SaiJunto()
    {
        _cenario.Classificacao.Calculando(DocumentoDeTeste.Vagas(1, new("AC", 1), new("LI_EP", 1)), [.. Enumerable.Range(1000, 32_000)
            .Select(static numero => Pessoa(numero, ComNota(700m)).Concorrendo("AC LI_EP").Escolhendo(DocumentoDeTeste.CursoA))]);
        _cenario.Classificacao.SemPareceres();

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.InscricoesSemParecer,
            PublicacaoDoResultadoErrorCodes.DocumentoComAnexosDemais, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        resposta.ImpedimentosDaPrimeiraPublicacao![0].Mensagem.Should().Contain("Inscrições sem parecer sobre o cálculo atual: 32000.");
    }

    [Fact(DisplayName = "O resultado definitivo é conferido sem exigir pareceres")]
    public async Task Consultar_Definitivo_NaoExigeParecer()
    {
        CenarioDosImpedimentosDaPublicacao definitivo = new(PapelDaPublicacaoPrevista.Definitivo);
        definitivo.Classificacao.SemPareceres();
        await definitivo.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.Pronto);

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await definitivo.ConsultadoAsync();

        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado);
        resposta.Documento!.Atual.Should().BeTrue();
    }

    [Fact(DisplayName = "A configuração incompleta aparece como causa e como impedimento, sem procurar o cálculo")]
    public async Task Consultar_ConfiguracaoIncompleta_NaoProcuraOCalculo()
    {
        Preparar(Situacao.SemOrdemDeOcupacao);

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        resposta.Exigencia.Codigo.Should().Be("CONFIGURACAO_INCOMPLETA");
        resposta.Causas.Should().NotBeEmpty().And.Equal(resposta.ImpedimentosDaPrimeiraPublicacao);
        resposta.CalculoId.Should().BeNull();
        await _cenario.Publicacao.Ultimos.DidNotReceiveWithAnyArgs().LerAsync(default!, default);
    }

    [Fact(DisplayName = "A classificação que vem de fora do sistema diz por que não tem cálculo, e nada impede publicá-la")]
    public async Task Consultar_ClassificacaoImportada_NaoExigeCalculoNemDocumento()
    {
        Preparar(Situacao.ClassificacaoImportada);

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        resposta.Exigencia.Codigo.Should().Be("SEM_CALCULO_NO_SISTEMA");
        resposta.Causas.Should().NotBeEmpty();
        (resposta.CalculoId, resposta.Documento).Should().Be((null, null));
        resposta.ImpedimentosDaPrimeiraPublicacao.Should().BeEmpty();
    }

    [Theory(DisplayName = "Do item já publicado, a consulta diz o cálculo do ato, ou que não houve, e não confere o que falta")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_JaPublicado_NaoConfereOQueFalta(bool comCalculo)
    {
        DocumentoDoResultado documento = await _cenario.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid publicado = _cenario.Classificacao.Calculo.Id;
        _cenario.Classificacao.ComResultadoPublicado(comCalculo);
        _cenario.Publicacao.ComUltimo(_cenario.Publicacao.Ultimo with { Id = Guid.CreateVersion7() });
        _cenario.Publicacao.Ultimos.ClearReceivedCalls();

        ImpedimentosDaPublicacaoDoResultadoDto resposta = await _cenario.ConsultadoAsync();

        resposta.CalculoId.Should().Be(comCalculo ? publicado : null);
        resposta.ImpedimentosDaPrimeiraPublicacao.Should().BeNull();
        Documento(resposta).Should().Be((documento.Id, "PRONTO", null));
        await _cenario.Publicacao.Ultimos.DidNotReceiveWithAnyArgs().LerAsync(default!, default);
    }

    [Fact(DisplayName = "O item que não decide a classificação é recusado antes de qualquer leitura do cálculo ou do documento")]
    public async Task Consultar_ItemSemClassificacao_Recusa()
    {
        _cenario.Publicacao.Fase = ProcessosDeTeste.FaseDoResultado(PapelDaPublicacaoPrevista.Preliminar, TipoMotivoDeDecisao.HomologacaoDasInscricoes);

        Result<ImpedimentosDaPublicacaoDoResultadoDto> resposta = await _cenario.ConsultarAsync();

        resposta.Error!.Code.Should().Be(CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao);
        await _cenario.Publicacao.Ultimos.DidNotReceiveWithAnyArgs().LerAsync(default!, default);
        await _cenario.Classificacao.Documentos.DidNotReceiveWithAnyArgs().ObterUltimoDeCalculoNoCicloAsync(default!, default);
    }

    [Fact(DisplayName = "A versão autorizada que não é do processo encerra a consulta")]
    public async Task Consultar_VersaoDeOutroProcesso_Recusa()
    {
        Result<ImpedimentosDaPublicacaoDoResultadoDto> resposta = await _cenario.ConsultarAsync(versaoAutorizada: Guid.CreateVersion7());

        resposta.IsFailure.Should().BeTrue();
        await _cenario.Classificacao.Documentos.DidNotReceiveWithAnyArgs().ObterUltimoDeCalculoNoCicloAsync(default!, default);
    }

    [Theory(DisplayName = "A conta só pode abrir os arquivos com as duas permissões de consultar os dados")]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public async Task Consultar_PermissoesDosArquivos_DizSePodeAbrir(bool identificadores, bool sensiveis, bool esperado)
    {
        if (identificadores) _cenario.Conceder(PermissaoSelecao.DadosIdentificadoresConsultar);
        if (sensiveis) _cenario.Conceder(PermissaoSelecao.DadosSensiveisConsultar);

        (await _cenario.ConsultadoAsync()).ContaPodeAbrirArquivos.Should().Be(esperado);
    }

    private static IEnumerable<string> Codigos(ImpedimentosDaPublicacaoDoResultadoDto resposta) =>
        resposta.ImpedimentosDaPrimeiraPublicacao!.Select(static causa => causa.Codigo);

    private static (Guid Id, string Situacao, bool? Atual) Documento(ImpedimentosDaPublicacaoDoResultadoDto resposta) =>
        (resposta.Documento!.Id, resposta.Documento.Situacao.Codigo, resposta.Documento.Atual);
}
