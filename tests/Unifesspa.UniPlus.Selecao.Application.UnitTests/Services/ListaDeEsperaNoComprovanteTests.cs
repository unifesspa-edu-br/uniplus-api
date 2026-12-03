namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ComprovanteDeTeste;

public sealed class ListaDeEsperaNoComprovanteTests
{
    [Fact]
    public void Montar_DeclaracaoLigadaSemIndicacao_RetornaNaoParticipacao()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas());

        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante, ComPergunta(Envelope()));

        dto.EscolhasDeCurso.IndicaCursoDaListaDeEspera.Should().BeTrue();
        dto.EscolhasDeCurso.OrdemDaOpcaoNaListaDeEspera.Should().BeNull();
    }

    private static EnvelopeReidratado ComPergunta(EnvelopeReidratado anterior)
    {
        VagasDeclaradas vagas = anterior.Configuracao.Vagas;
        VagasDeclaradas alteradas = new(vagas.DistribuicaoVagas, new(1, true), vagas.AplicaFada, vagas.Fada, vagas.Cascata, vagas.AtendimentoEspecializado);
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComVagas(anterior.Configuracao, alteradas);
        return new(configuracao, anterior.Dados, anterior.HashDocumento, anterior.FusoHorario, anterior.Retificacao, anterior.Conformidade, anterior.DadosDeCatalogo);
    }
}
