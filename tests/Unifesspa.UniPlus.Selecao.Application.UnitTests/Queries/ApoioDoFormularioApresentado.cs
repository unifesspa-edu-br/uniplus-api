namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Montagens comuns dos testes do formulário apresentado: divulgação, registro de codecs, envelope reidratado e chamada ao handler.</summary>
internal static class ApoioDoFormularioApresentado
{
    /// <summary>
    /// A versão que o registro de codecs FAKE (<see cref="RegistroReconhecendoVersaoCorrente"/>)
    /// declara como única capacidade de leitura — o caso corrente de todo teste que não é sobre o
    /// verificação da versão em si.
    /// </summary>
    internal const string VersaoCorrenteReconhecida = "0.0.10";

    internal static readonly TimeProvider Relogio = TimeProvider.System;

    /// <summary>
    /// Substituto da porta reconhecendo, como única capacidade de leitura, exatamente
    /// <see cref="VersaoCorrenteReconhecida"/> — o mesmo perfil do registro de produção, que hoje
    /// tem um único codec vivo (ADR-0110 Emenda 2).
    /// </summary>
    internal static readonly IRegistroCodecsEnvelope RegistroReconhecendoVersaoCorrente =
        CriarRegistroReconhecendo(VersaoCorrenteReconhecida);

    /// <summary>
    /// Ato que confirmou a publicidade da versão servida. Único em todo o arquivo: os testes não
    /// são sobre QUAL versão a divulgação aponta — isso é dos testes da vitrine —, e sim sobre o
    /// que a projeção faz com a versão que ela aponta.
    /// </summary>
    internal static readonly Guid IdDoAtoDaVersao = Guid.CreateVersion7();

    /// <summary>Os endereços do acervo público, com o endereço base da borda fixado para o teste, sobre a divulgação lida.</summary>
    internal static IEnderecoNoAcervoPublico Enderecos(ICertameDivulgadoRepository divulgacao)
    {
        IEnderecoNoAcervoPublico acervo = Substitute.For<IEnderecoNoAcervoPublico>();
        acervo.De(Arg.Any<string>()).Returns(static chamada => new Uri($"https://acervo.teste/{chamada.Arg<string>()}"));
        return acervo;
    }

    internal static Task<Result<FormularioApresentadoDoProcessoDto>> HandleAsync(
        IProcessoSeletivoRepository repository,
        Guid processoId,
        ICertameDivulgadoRepository? divulgadoRepository = null,
        string formularioCodigo = FormularioDeTeste.CodigoDaInscricao)
    {
        ICertameDivulgadoRepository divulgacao = divulgadoRepository ?? RepositorioComDivulgacao(processoId);
        return ObterFormularioApresentadoQueryHandler.Handle(
            new ObterFormularioApresentadoQuery(processoId, formularioCodigo),
            repository,
            RegistroReconhecendoVersaoCorrente,
            Enderecos(divulgacao),
            CancellationToken.None);
    }

    /// <summary>Repositório cuja linha de divulgação existe e cujo ato já teve os documentos copiados ao acervo — o processo É público.</summary>
    internal static ICertameDivulgadoRepository RepositorioComDivulgacao(Guid processoId)
    {
        CertameDivulgado divulgado = Divulgado(processoId);
        divulgado.RegistrarEnderecos(IdDoAtoDaVersao, "https://acervo.teste/edital.pdf", []);
        return RepositorioDe(divulgado);
    }

    internal static CertameDivulgado Divulgado(Guid processoId)
    {
        CertameDivulgado divulgado = CertameDivulgado.Criar(processoId, new(1, IdDoAtoDaVersao, new string('a', 64), "1", """{"nome":"documento"}""", DataHoraFixa), new FacetasDoCertameDivulgado("certame-formulario", "Certame", "001/2026", ["AC"], DataHoraFixa, DataHoraFixa.AddDays(30)));
        divulgado.AbrirEntradaDoAto(new(IdDoAtoDaVersao, 1, "Ato", null, null, null, new DateOnly(2026, 12, 10)));
        return divulgado;
    }

    internal static ICertameDivulgadoRepository RepositorioDe(CertameDivulgado divulgado)
    {
        ICertameDivulgadoRepository repositorio = Substitute.For<ICertameDivulgadoRepository>();
        repositorio.ObterParaLeituraAsync(divulgado.Id, Arg.Any<CancellationToken>()).Returns(divulgado);
        return repositorio;
    }

    internal static readonly DateTimeOffset DataHoraFixa = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    internal static IRegistroCodecsEnvelope CriarRegistroReconhecendo(params string[] schemaVersionsReconhecidas)
    {
        IRegistroCodecsEnvelope registro = Substitute.For<IRegistroCodecsEnvelope>();
        registro.LeAVersao(Arg.Is<string>(s => schemaVersionsReconhecidas.Contains(s))).Returns(true);
        registro.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Success(EnvelopeCom()));
        return registro;
    }

    internal static IRegistroCodecsEnvelope RegistroReidratando(EnvelopeReidratado envelope)
    {
        IRegistroCodecsEnvelope registro = CriarRegistroReconhecendo(VersaoCorrenteReconhecida);
        registro.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Success(envelope));
        return registro;
    }

    /// <summary>
    /// A reidratação de um processo com os formulários dados, sobre a estrutura de um processo
    /// conforme. Sem formulários, nenhum código tem o que servir.
    /// </summary>
    internal static EnvelopeReidratado EnvelopeCom(params FormularioProcesso[] formularios) => EnvelopeComDatas([], formularios);

    internal static EnvelopeReidratado EnvelopeComDatas(IReadOnlyList<Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.DatasDeReferenciaDosDados.DataDoDado> datas, params FormularioProcesso[] formularios) =>
        EnvelopeDoProcesso(ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU"), datas, formularios);

    internal static EnvelopeReidratado EnvelopeDoProcesso(ProcessoSeletivo processo,
        IReadOnlyList<Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.DatasDeReferenciaDosDados.DataDoDado> datas, params FormularioProcesso[] formularios)
    {
        return new EnvelopeReidratado(
            new ConfiguracaoPublicada(
            CronogramaDeclarado.DasIdentidades(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. processo.CronogramaFases], processo.IdentidadesDasBancas),
            new AvaliacaoDeclarada([.. processo.Etapas], [.. processo.CriteriosDesempate], processo.Classificacao!),
            new VagasDeclaradas([.. processo.DistribuicaoVagas], new(1, false), processo.Fada is not null,
                processo.Fada, null, processo.AtendimentoEspecializado!, null),
            new ExigenciasDeclaradas([.. processo.DocumentosExigidos], []),
            new ColetaDeclarada([], [], formularios, [], [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null)
            { DatasDeReferenciaDosDados = datas },
            DadosEdital.Criar(
                "001/2026", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Sao_Paulo", retificacao: null, conformidade: null, new DadosDeCatalogoDaConfiguracaoPublicada());
    }

    /// <summary>Um formulário só com blocos: o de comprovação documental, quando pedido, e o de revisão e aceite.</summary>
    internal static FormularioProcesso Formulario(string codigo, Guid? faseId, bool comComprovacao) =>
        FormularioProcesso.Criar(
            new FormularioDeclarado(CodigoDoFormulario.Criar(codigo).Value!, faseId, Obrigatorio: true), CronogramaDoProcesso.Do([]), null,
            [
                .. comComprovacao
                    ? [PaginaDoFormulario.Criar(new PaginaEstrutura("DOCUMENTOS", 0, TipoPaginaFormulario.Bloco, BlocoSistema.ComprovacaoDocumental), "Documentos", null, null).Value!]
                    : Array.Empty<PaginaDoFormulario>(),
                PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
            ]).Value!;

    internal static Task<Result<FormularioApresentadoDoProcessoDto>> HandleAsync(
        Guid processoId, string envelopeJson, EnvelopeReidratado reidratado, string formularioCodigo,
        ICertameDivulgadoRepository? divulgacao = null)
    {
        ICertameDivulgadoRepository lida = divulgacao ?? RepositorioComDivulgacao(processoId);
        return ObterFormularioApresentadoQueryHandler.Handle(
            new ObterFormularioApresentadoQuery(processoId, formularioCodigo),
            MockComVersaoVigente(processoId, envelopeJson),
            RegistroReidratando(reidratado),
            Enderecos(lida),
            CancellationToken.None);
    }

    internal static IProcessoSeletivoRepository MockComVersaoVigente(
        Guid processoId, string envelopeJson, string schemaVersion = VersaoCorrenteReconhecida)
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            processoId, new DocumentoCongelado(Encoding.UTF8.GetBytes(envelopeJson), schemaVersion, "canonical-json/sha256@v1", new string('a', 64)),
            IdDoAtoDaVersao, "user-conta-123", DataHoraFixa);

        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterVersaoAtualAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(versao);
        return repository;
    }
}
