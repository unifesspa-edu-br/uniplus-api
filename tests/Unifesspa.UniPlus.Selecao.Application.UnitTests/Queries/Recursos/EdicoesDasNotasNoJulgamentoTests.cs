namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EdicoesDasNotasNoJulgamentoTests
{
    private readonly LeituraDoContextoDasNotasTests _apoio = new();

    [Fact]
    public async Task Handle_EdicaoIndicada_OfereceEdicao()
    {
        (_, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        _apoio.PrepararNotaAnterior(curso, "2024", false);
        _apoio.Cenario.LeituraDasNotas = _apoio.CriarLeitura(edital);
        JulgamentoDeRecursoParaABancaDto resposta = (await _apoio.Cenario.ConsultarAsync()).ValorEsperado();
        resposta.EdicoesDoEnemQueAceitamNota.Should().ContainSingle().Which.Should().Be(new EdicaoQueAceitaNotaDto("2024", true));
        resposta.ImpedimentoDasNotas.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ProcessoSemEnem_OmiteOsDoisCampos()
    {
        (_, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        _apoio.Cenario.LeituraDasNotas = _apoio.CriarLeitura(edital, false);
        JulgamentoDeRecursoParaABancaDto resposta = (await _apoio.Cenario.ConsultarAsync()).ValorEsperado();
        resposta.EdicoesDoEnemQueAceitamNota.Should().BeNull();
        resposta.ImpedimentoDasNotas.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ConflitoDoInep_InformaImpedimento()
    {
        (ConfiguracaoPublicada edital, _) = _apoio.PrepararConflitoSemDecisao(FormaDaEvidenciaDoInep.ComResultado);
        _apoio.Cenario.LeituraDasNotas = _apoio.CriarLeitura(edital);
        JulgamentoDeRecursoParaABancaDto resposta = (await _apoio.Cenario.ConsultarAsync()).ValorEsperado();
        resposta.EdicoesDoEnemQueAceitamNota.Should().BeNull();
        resposta.ImpedimentoDasNotas!.Codigo.Should().Be(JulgamentoDeRecursoErrorCodes.ConflitoDoInep);
        resposta.ImpedimentoDasNotas.Mensagem.Should().Be("Há duas linhas do INEP sem decisão para esta inscrição. Quem decide é o avaliador designado da banca de importação das notas do INEP, nos conflitos da importação; depois disso a nota pode ser proposta.");
    }

    [Fact]
    public async Task Handle_FalhaDeDominio_PreservaRespostaEErro()
    {
        IProcessoSeletivoRepository processo = Substitute.For<IProcessoSeletivoRepository>();
        LeituraDoContextoDasNotas leitura = new(new(processo, new EnvelopeCodec()), Substitute.For<IInscritosDaEdicaoDoEnem>(),
            Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>(), new(Substitute.For<IAvaliacoesDaEtapaReader>(),
                Substitute.For<ILeitorDosConflitosDoRetornoDoInep>()));
        CenarioDaBancaQueJulga cenario = _apoio.Cenario;
        Result<ContextoDasNotasDaProposta> falha = await leitura.LerAsync(cenario.Julgamento.ProcessoSeletivoId,
            cenario.Julgamento.InscricaoId, cenario.Relogio.GetUtcNow(), default);
        cenario.LeituraDasNotas = leitura;
        JulgamentoDeRecursoParaABancaDto resposta = (await cenario.ConsultarAsync()).ValorEsperado();
        resposta.Id.Should().Be(cenario.Julgamento.Id);
        resposta.EdicoesDoEnemQueAceitamNota.Should().BeNull();
        (resposta.ImpedimentoDasNotas!.Codigo, resposta.ImpedimentoDasNotas.Mensagem).Should().Be((falha.Error!.Code, falha.Error.Message));
    }
}
