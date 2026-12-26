namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Text;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca de entrevista que avalia as pessoas convocadas, na versão vigente de um processo que existe só na memória do teste.</summary>
internal sealed class BancaComSessoesNaConfiguracaoDeTeste
{
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();

    internal BancaComSessoesNaConfiguracaoDeTeste()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca_etapa").Value!,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista, Guid.CreateVersion7()),
            RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);
        ProcessoSeletivo processo = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme("Agenda das bancas");
        processo.Etapas.Single().DefinirBancas([banca]);
        (BancaId, EtapaId, FaseId) = (banca.Id, processo.Etapas.Single().Id, processo.CronogramaFases.Single().Id);
        Publicar(ConfiguracaoPublicadaDeTeste.DoProcesso(processo));
    }

    internal Guid ProcessoId { get; } = Guid.CreateVersion7();
    internal Guid FaseId { get; }
    internal Guid EtapaId { get; }
    internal Guid BancaId { get; }

    internal ResolvedorDoAtoDaAgendaDasBancas Resolvedor() =>
        new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), Substitute.For<ICadastrosDaBancaReader>(), TimeProvider.System);

    private void Publicar(ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(ProcessoId,
            new DocumentoCongelado(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "conta-de-teste", DateTimeOffset.UnixEpoch);
        _processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        _codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(Reidratado(configuracao)));
    }

    private static EnvelopeReidratado Reidratado(ConfiguracaoPublicada configuracao) => new(configuracao,
        DadosEdital.Criar("001/2026", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
        new string('a', 64), "America/Belem", retificacao: null, conformidade: null, dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada());
}
