namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MinhasInscricoesEntreProcessosTests
{
    [Fact]
    public async Task Handle_VersaoAtualDeOutroProcesso_NaoUsaOfertasDoOutroProcesso()
    {
        Guid primeiroProcesso = Guid.NewGuid();
        Guid segundoProcesso = Guid.NewGuid();
        Guid curso = Guid.NewGuid();
        VersaoConfiguracao versao = ApoioDaListaDeInscricoes.NovaVersao(segundoProcesso);
        IRegistroCodecsEnvelope registro = ApoioDaListaDeInscricoes.RegistroDas((versao,
            ApoioDaListaDeInscricoes.EnvelopeComOfertas(OfertasDeTeste.DistribuicaoDoCurso(curso, "Curso fictício", "AC"))));
        IProcessoSeletivoRepository processos = ApoioDaListaDeInscricoes.ProcessosComVersoes([versao]);
        processos.ObterVersaoAtualAsync(segundoProcesso, Arg.Any<CancellationToken>()).Returns(versao);
        Inscricao primeira = ApoioDaListaDeInscricoes.ComOpcoes(PersonasDeTeste.FernandaDrumond, primeiroProcesso, versao.Id, curso, null);
        Inscricao segunda = ApoioDaListaDeInscricoes.ComOpcoes(PersonasDeTeste.FernandaDrumond, segundoProcesso, versao.Id, curso, null);
        Result<IReadOnlyList<MinhaInscricaoDto>> resultado = await ApoioDaListaDeInscricoes.ListarAsync([primeira, segunda],
            new ApoioDaListaDeInscricoes(DivulgacaoDeTeste.Relogio).Processos(ApoioDaListaDeInscricoes.CertamesDivulgados(), processos, registro));
        resultado.Value!.Single(i => i.InscricaoId == primeira.Id).OpcoesDeCurso.Should().BeEmpty();
        resultado.Value!.Single(i => i.InscricaoId == segunda.Id).OpcoesDeCurso.Should().ContainSingle();
    }
}
