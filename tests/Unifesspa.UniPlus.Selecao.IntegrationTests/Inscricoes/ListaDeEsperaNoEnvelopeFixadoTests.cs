namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDeInscricaoPublicada;
using static ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ListaDeEsperaNoEnvelopeFixadoTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task Resolver_ConfiguracaoFixadaDivergenteDoCadastro_UsaDeclaracaoCongelada()
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao("Processo fictício para versão fixada");
        processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue();
        CenarioDeInscricaoPublicada cenario = new(fixture);
        await using UniPlusDbContext db = cenario.CriarDbContext();
        (Guid id, InscricaoDto inscricao) = await cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        ProcessoSeletivoRepository repositorio = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        IRegistroCodecsEnvelope codec = await CodecDaVersaoAsync(repositorio, id);

        Result<ContextoDaVersaoFixada> resultado = await new ContextoDaVersaoFixadaResolver(repositorio, codec)
            .ResolverAsync(inscricao.Formulario.VersaoFormularioId, id, null, null, CancellationToken.None);

        processo.OpcoesDeCurso.IndicaCursoDaListaDeEspera.Should().BeFalse();
        resultado.Value!.Admitidas.OpcoesDeCurso.IndicaCursoDaListaDeEspera.Should().BeTrue();
    }

    private static async Task<IRegistroCodecsEnvelope> CodecDaVersaoAsync(ProcessoSeletivoRepository repositorio, Guid id)
    {
        VersaoConfiguracao versao = (await repositorio.ObterVersoesAsync(id, CancellationToken.None)).Single();
        EnvelopeReidratado original = RegistroCodecs.Reidratar(versao).Value!;
        return CodecComIndicacao(original, versao);
    }

    private static IRegistroCodecsEnvelope CodecComIndicacao(EnvelopeReidratado original, VersaoConfiguracao versao)
    {
        VagasDeclaradas vagas = original.Configuracao.Vagas;
        VagasDeclaradas fixadas = new(vagas.DistribuicaoVagas, new(vagas.OpcoesDeCurso.Numero, true), vagas.AplicaFada, vagas.Fada, vagas.Cascata, vagas.AtendimentoEspecializado, null);
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComVagas(original.Configuracao, fixadas);
        EnvelopeReidratado envelope = new(configuracao, original.Dados, original.HashDocumento, original.FusoHorario, original.Retificacao, original.Conformidade, original.DadosDeCatalogo);
        IRegistroCodecsEnvelope codec = Substitute.For<IRegistroCodecsEnvelope>();
        codec.LeAVersao(versao.SchemaVersion).Returns(true);
        codec.Reidratar(Arg.Is<VersaoConfiguracao>(v => v.Id == versao.Id)).Returns(Result<EnvelopeReidratado>.Success(envelope));
        return codec;
    }
}
