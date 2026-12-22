namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Update;

using NSubstitute;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class SincronizacaoDasLinhasDaInscricaoTests
{
    [Fact]
    public void Sincronizar_OutroPreenchimento_PreservaLinhasNaoSelecionadas()
    {
        using MonolitoDbContext contexto = CriarContexto();
        RespostaDaInscricaoRecord primeira = Resposta(Guid.NewGuid(), "DADO");
        contexto.Attach(primeira);
        RespostaDaInscricaoRecord segunda = Resposta(Guid.NewGuid(), "OUTRO");
        LinhasDaInscricao desejadas = LinhasDaInscricao.Vazias;
        desejadas.Respostas.Add(segunda);
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(LinhasDaInscricao.Vazias, desejadas);
        contexto.Entry(primeira).State.Should().Be(EntityState.Unchanged);
        contexto.Entry(segunda).State.Should().Be(EntityState.Added);
        segunda.PreenchimentoId.Should().NotBe(primeira.PreenchimentoId);
    }

    [Fact]
    public void Sincronizar_FormularioRemovido_ExcluiPessoaEResposta()
    {
        using MonolitoDbContext contexto = CriarContexto();
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = Pessoa(Guid.NewGuid());
        RespostaDaInscricaoRecord resposta = Resposta(pessoa.PreenchimentoId, "DADO");
        resposta.OcorrenciaId = pessoa.Id;
        contexto.AttachRange(pessoa, resposta);
        LinhasDaInscricao atuais = LinhasDaInscricao.Vazias;
        atuais.Ocorrencias.Add(pessoa);
        atuais.Respostas.Add(resposta);
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(atuais, LinhasDaInscricao.Vazias);
        contexto.Entry(pessoa).State.Should().Be(EntityState.Deleted);
        contexto.Entry(resposta).State.Should().Be(EntityState.Deleted);
    }

    [Fact]
    public void Sincronizar_PessoaMudaDeFormulario_ConservaLinhaETrocaPreenchimento()
    {
        using MonolitoDbContext contexto = CriarContexto();
        OcorrenciaDeGrupoDaInscricaoRecord anterior = Pessoa(Guid.NewGuid());
        OcorrenciaDeGrupoDaInscricaoRecord nova = Pessoa(Guid.NewGuid());
        nova.InscricaoId = anterior.InscricaoId;
        contexto.Attach(anterior);
        LinhasDaInscricao atuais = LinhasDaInscricao.Vazias;
        LinhasDaInscricao desejadas = LinhasDaInscricao.Vazias;
        atuais.Ocorrencias.Add(anterior);
        desejadas.Ocorrencias.Add(nova);
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(atuais, desejadas);
        anterior.PreenchimentoId.Should().Be(nova.PreenchimentoId);
        contexto.Entry(anterior).State.Should().Be(EntityState.Modified);
        contexto.Entry(nova).State.Should().Be(EntityState.Detached);
    }

    [Fact]
    public void ConsultasParaGravar_OutroPreenchimento_ExcluemSuasLinhas()
    {
        Guid inscricao = Guid.NewGuid();
        Guid permitido = Guid.NewGuid();
        Guid outro = Guid.NewGuid();
        RespostaDaInscricaoRecord[] respostas = [new() { InscricaoId = inscricao, PreenchimentoId = permitido }, new() { InscricaoId = inscricao, PreenchimentoId = outro }];
        EnderecoDaInscricaoRecord[] enderecos = [new() { InscricaoId = inscricao, PreenchimentoId = permitido }, new() { InscricaoId = inscricao, PreenchimentoId = outro }];
        OcorrenciaDeGrupoDaInscricaoRecord[] pessoas = [new() { InscricaoId = inscricao, PreenchimentoId = permitido }, new() { InscricaoId = inscricao, PreenchimentoId = outro }];
        LinhasDaInscricao.RespostasParaGravar(respostas.AsQueryable(), inscricao, [permitido]).Should().Equal(respostas[0]);
        LinhasDaInscricao.EnderecosParaGravar(enderecos.AsQueryable(), inscricao, [permitido]).Should().Equal(enderecos[0]);
        LinhasDaInscricao.PessoasParaGravar(pessoas.AsQueryable(), inscricao, [permitido]).Should().Equal(pessoas[0]);
    }

    [Fact]
    public void ParaGravar_FormularioRetirado_SelecionaApenasRascunhoRetiradoEAtual()
    {
        Guid inscricao = Guid.NewGuid();
        PreenchimentoDoFormularioRecord antigo = Preenchimento(inscricao, "ANTIGO", "INSCRICAO", SituacaoDoPreenchimento.Rascunho);
        PreenchimentoDoFormularioRecord enviado = Preenchimento(inscricao, "ENVIADO", "INSCRICAO", SituacaoDoPreenchimento.Enviado);
        PreenchimentoDoFormularioRecord outraFase = Preenchimento(inscricao, "OUTRO", "HABILITACAO", SituacaoDoPreenchimento.Rascunho);
        PreenchimentoDoFormularioRecord atual = Preenchimento(inscricao, "ATUAL", "INSCRICAO", SituacaoDoPreenchimento.Enviado);
        PreenchimentoDoFormularioRecord[] existentes = [antigo, enviado, outraFase, atual];
        PreenchimentosDaInscricao.ParaGravar(existentes.AsQueryable(), inscricao, ["ATUAL"], ["ANTIGO", "ENVIADO"])
            .Should().BeEquivalentTo([antigo, atual]);
    }

    [Fact]
    public void LerInscricoes_OutrosMotivosERecurso_ExcluiSuasLinhas()
    {
        Guid inscricao = Guid.NewGuid();
        PreenchimentoDoFormularioRecord formulario = Preenchimento(inscricao, "ATUAL", "INSCRICAO", SituacaoDoPreenchimento.Rascunho);
        PreenchimentoDoFormularioRecord outro = Preenchimento(inscricao, "OUTRO", "INSCRICAO", SituacaoDoPreenchimento.Rascunho);
        outro.Motivo = MotivoDoPreenchimento.Importacao;
        PreenchimentoDoFormularioRecord recurso = Preenchimento(inscricao, "RECURSO", "INSCRICAO", SituacaoDoPreenchimento.Rascunho);
        recurso.RecursoId = Guid.NewGuid();
        IQueryable<Guid> ids = LinhasDaInscricao.PreenchimentosParaLer(new[] { formulario, outro, recurso }.AsQueryable(), [inscricao]);
        RespostaDaInscricaoRecord[] respostas = [.. new[] { formulario, outro, recurso }.Select(p => new RespostaDaInscricaoRecord { InscricaoId = inscricao, PreenchimentoId = p.Id })];
        EnderecoDaInscricaoRecord[] enderecos = [.. respostas.Select(r => new EnderecoDaInscricaoRecord { InscricaoId = inscricao, PreenchimentoId = r.PreenchimentoId })];
        OcorrenciaDeGrupoDaInscricaoRecord[] pessoas = [.. respostas.Select(r => new OcorrenciaDeGrupoDaInscricaoRecord { InscricaoId = inscricao, PreenchimentoId = r.PreenchimentoId })];
        LinhasDaInscricao.RespostasParaLer(respostas.AsQueryable(), [inscricao], ids).Should().Equal(respostas[0]);
        LinhasDaInscricao.EnderecosParaLer(enderecos.AsQueryable(), [inscricao], ids).Should().Equal(enderecos[0]);
        LinhasDaInscricao.PessoasParaLer(pessoas.AsQueryable(), [inscricao], ids).Should().Equal(pessoas[0]);
    }

    [Fact]
    public void RespostasParaLer_RespostaDeRecursoNoPreenchimentoDaInscricao_FicaFora()
    {
        Guid inscricao = Guid.NewGuid();
        Guid preenchimento = Guid.NewGuid();
        RespostaDaInscricaoRecord[] respostas = [new() { InscricaoId = inscricao, PreenchimentoId = preenchimento },
            new() { InscricaoId = inscricao, PreenchimentoId = preenchimento, RecursoId = Guid.NewGuid() }];
        LinhasDaInscricao.RespostasParaLer(respostas.AsQueryable(), [inscricao], new[] { preenchimento }.AsQueryable()).Should().Equal(respostas[0]);
    }

    [Fact]
    public void PorInscricao_LinhasDeDuasInscricoesEUmaSemLinha_SeparaCadaUmaNaOrdemLida()
    {
        (Guid primeira, Guid segunda, Guid semLinha) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        RespostaDaInscricaoRecord[] respostas = [new() { InscricaoId = primeira }, new() { InscricaoId = segunda }, new() { InscricaoId = primeira }];
        LinhasDaInscricao lidas = new([.. respostas], [new() { InscricaoId = segunda }], [new() { InscricaoId = primeira }],
            [new() { InscricaoId = segunda }], [new() { InscricaoId = primeira }]);

        IReadOnlyDictionary<Guid, LinhasDaInscricao> porInscricao = lidas.PorInscricao([primeira, segunda, semLinha]);

        porInscricao[primeira].Should().BeEquivalentTo(new LinhasDaInscricao([respostas[0], respostas[2]], [], [.. lidas.Ocorrencias], [], [.. lidas.Preenchimentos]));
        porInscricao[segunda].Should().BeEquivalentTo(new LinhasDaInscricao([respostas[1]], [.. lidas.Enderecos], [], [.. lidas.Aceites], []));
        porInscricao[semLinha].Should().BeEquivalentTo(LinhasDaInscricao.Vazias);
    }

    [Fact]
    public void FormularioRemovido_RascunhoSemVinculos_RemoveLinhasEPreenchimento()
    {
        using MonolitoDbContext contexto = CriarContexto();
        Guid inscricao = Guid.NewGuid();
        PreenchimentoDoFormularioRecord antigo = Preenchimento(inscricao, "ANTIGO", "INSCRICAO", SituacaoDoPreenchimento.Rascunho);
        PreenchimentoDoFormularioRecord enviado = Preenchimento(inscricao, "ENVIADO", "INSCRICAO", SituacaoDoPreenchimento.Enviado);
        RespostaDaInscricaoRecord resposta = Resposta(antigo.Id, "DADO");
        contexto.AttachRange(antigo, enviado, resposta);
        List<PreenchimentoDoFormularioRecord> selecionados = [.. PreenchimentosDaInscricao.ParaGravar(new[] { antigo, enviado }.AsQueryable(), inscricao, [], ["ANTIGO", "ENVIADO"])];
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(new([resposta], [], [], [], selecionados), LinhasDaInscricao.Vazias);
        foreach (PreenchimentoDoFormularioRecord preenchimento in selecionados)
            PreenchimentosDaInscricao.RemoverSemVinculos(contexto, preenchimento, false, false);
        contexto.Entry(resposta).State.Should().Be(EntityState.Deleted);
        contexto.Entry(antigo).State.Should().Be(EntityState.Deleted);
        contexto.Entry(enviado).State.Should().Be(EntityState.Unchanged);
        selecionados.Should().ContainSingle().Which.Should().BeSameAs(antigo);
    }

    [Fact]
    public void Sincronizar_FormularioRetirado_PreservaLinhasDoFormularioMantidoNaMesmaFase()
    {
        using MonolitoDbContext contexto = CriarContexto();
        Guid inscricao = Guid.NewGuid();
        PreenchimentoDoFormularioRecord retirado = Preenchimento(inscricao, "ANTIGO", "INSCRICAO", SituacaoDoPreenchimento.Rascunho);
        PreenchimentoDoFormularioRecord mantido = Preenchimento(inscricao, "ATUAL", "INSCRICAO", SituacaoDoPreenchimento.Rascunho);
        RespostaDaInscricaoRecord antiga = Resposta(retirado.Id, "ANTIGO");
        RespostaDaInscricaoRecord atual = Resposta(mantido.Id, "ATUAL");
        contexto.AttachRange(retirado, mantido, antiga, atual);
        List<PreenchimentoDoFormularioRecord> selecionados = [.. PreenchimentosDaInscricao.ParaGravar(new[] { retirado, mantido }.AsQueryable(), inscricao, ["ATUAL"], ["ANTIGO"])];
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(new([antiga, atual], [], [], [], selecionados), new([atual], [], [], [], selecionados));
        contexto.Entry(antiga).State.Should().Be(EntityState.Deleted);
        contexto.Entry(atual).State.Should().NotBe(EntityState.Deleted);
    }

    [Fact]
    public void AceitesParaGravar_OutroPreenchimento_ExcluiAceite()
    {
        Guid inscricao = Guid.NewGuid();
        Guid permitido = Guid.NewGuid();
        AceiteDaInscricaoRecord[] aceites = [new() { InscricaoId = inscricao, PreenchimentoId = permitido }, new() { InscricaoId = inscricao, PreenchimentoId = Guid.NewGuid() }];
        LinhasDaInscricao.AceitesParaGravar(aceites.AsQueryable(), inscricao, [permitido]).Should().Equal(aceites[0]);
    }

    [Fact]
    public void AceitesParaLer_OutroPreenchimento_ExcluiAceite()
    {
        Guid inscricao = Guid.NewGuid();
        Guid permitido = Guid.NewGuid();
        AceiteDaInscricaoRecord[] aceites = [new() { InscricaoId = inscricao, PreenchimentoId = permitido }, new() { InscricaoId = inscricao, PreenchimentoId = Guid.NewGuid() }];
        LinhasDaInscricao.AceitesParaLer(aceites.AsQueryable(), [inscricao], new[] { permitido }.AsQueryable()).Should().Equal(aceites[0]);
    }

    [Fact]
    public void Sincronizar_AceitesDeMesmaOrdemEmFormulariosDiferentes_PreservaAmbos()
    {
        using MonolitoDbContext contexto = CriarContexto();
        AceiteDaInscricaoRecord primeiro = new() { Id = Guid.NewGuid(), PreenchimentoId = Guid.NewGuid(), Ordem = 0 };
        AceiteDaInscricaoRecord segundo = new() { Id = Guid.NewGuid(), PreenchimentoId = Guid.NewGuid(), Ordem = 0 };
        contexto.AttachRange(primeiro, segundo);
        LinhasDaInscricao atuais = new([], [], [], [primeiro, segundo], []);
        LinhasDaInscricao desejadas = new([], [], [], [new() { PreenchimentoId = primeiro.PreenchimentoId }, new() { PreenchimentoId = segundo.PreenchimentoId }], []);
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(atuais, desejadas);
        contexto.Entry(primeiro).State.Should().NotBe(EntityState.Deleted);
        contexto.Entry(segundo).State.Should().NotBe(EntityState.Deleted);
    }

    private static PreenchimentoDoFormularioRecord Preenchimento(Guid inscricao, string codigo, string fase, SituacaoDoPreenchimento situacao) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = inscricao,
        FormularioCodigo = codigo,
        FaseChave = fase,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = situacao,
    };

    [Fact]
    public void Sincronizar_RespostaMudaDeFormulario_ExcluiAntesDeInserir()
    {
        using MonolitoDbContext contexto = CriarContexto();
        RespostaDaInscricaoRecord antiga = Resposta(Guid.NewGuid(), "DADO");
        RespostaDaInscricaoRecord nova = Resposta(Guid.NewGuid(), "DADO");
        nova.InscricaoId = antiga.InscricaoId;
        contexto.Attach(antiga);
        contexto.Remove(antiga);
        contexto.Add(nova);
        IUpdateAdapter adaptador = contexto.GetService<IUpdateAdapterFactory>().Create();
        IEnumerable<ModificationCommandBatch> comandos = contexto.GetService<ICommandBatchPreparer>().BatchCommands(adaptador.GetEntriesToSave(), adaptador);
        comandos.SelectMany(c => c.ModificationCommands).Select(c => c.EntityState).Should().Equal(EntityState.Deleted, EntityState.Added);
    }

    [Fact]
    public void Sincronizar_PessoaERespostaMudamDeFormulario_ReligaRespostaAPessoa()
    {
        using MonolitoDbContext contexto = CriarContexto();
        OcorrenciaDeGrupoDaInscricaoRecord antiga = Pessoa(Guid.NewGuid());
        OcorrenciaDeGrupoDaInscricaoRecord nova = Pessoa(Guid.NewGuid());
        nova.InscricaoId = antiga.InscricaoId;
        RespostaDaInscricaoRecord respostaAntiga = RespostaDaPessoa(antiga);
        RespostaDaInscricaoRecord respostaNova = RespostaDaPessoa(nova);
        contexto.AttachRange(antiga, respostaAntiga);
        LinhasDaInscricao atuais = new([respostaAntiga], [], [antiga], [], []);
        LinhasDaInscricao desejadas = new([respostaNova], [], [nova], [], []);
        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(atuais, desejadas);
        respostaNova.OcorrenciaId.Should().Be(antiga.Id);
        antiga.PreenchimentoId.Should().Be(nova.PreenchimentoId);
        contexto.Entry(antiga).State.Should().Be(EntityState.Modified);
    }

    [Fact]
    public void Sincronizar_ValorGuardadoEmOutroPreenchimento_AtualizaALinhaNoLugar()
    {
        using MonolitoDbContext contexto = CriarContexto();
        RespostaDaInscricaoRecord atual = Resposta(Guid.NewGuid(), "DADO");
        EnderecoDaInscricaoRecord enderecoAtual = Endereco(atual);
        RespostaDaInscricaoRecord desejada = Resposta(Guid.NewGuid(), "DADO");
        desejada.InscricaoId = atual.InscricaoId;
        contexto.AttachRange(atual, enderecoAtual);

        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(
            new([atual], [enderecoAtual], [], [], []), new([desejada], [Endereco(desejada)], [], [], []));

        atual.PreenchimentoId.Should().Be(desejada.PreenchimentoId);
        enderecoAtual.PreenchimentoId.Should().Be(desejada.PreenchimentoId);
        contexto.ChangeTracker.Entries().Select(static e => e.State).Should().Equal(EntityState.Modified, EntityState.Modified);
    }

    [Fact]
    public void Sincronizar_MesmoDadoEmOutroRecurso_NaoSeConfunde()
    {
        using MonolitoDbContext contexto = CriarContexto();
        RespostaDaInscricaoRecord semRecurso = Resposta(Guid.NewGuid(), "DADO");
        RespostaDaInscricaoRecord doRecurso = Resposta(Guid.NewGuid(), "DADO");
        (doRecurso.InscricaoId, doRecurso.RecursoId) = (semRecurso.InscricaoId, Guid.NewGuid());
        EnderecoDaInscricaoRecord[] enderecos = [Endereco(semRecurso), Endereco(doRecurso)];
        contexto.AttachRange(semRecurso, doRecurso, enderecos[0], enderecos[1]);
        LinhasDaInscricao atuais = new([semRecurso, doRecurso], [.. enderecos], [], [], []);

        new SincronizacaoDasLinhasDaInscricao(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).Sincronizar(
            atuais, new([semRecurso, doRecurso], [.. enderecos], [], [], []));

        contexto.ChangeTracker.Entries().Should().HaveCount(4).And.OnlyContain(static e => e.State == EntityState.Unchanged);
    }

    private static EnderecoDaInscricaoRecord Endereco(RespostaDaInscricaoRecord resposta) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = resposta.InscricaoId,
        PreenchimentoId = resposta.PreenchimentoId,
        RecursoId = resposta.RecursoId,
        DadoCodigo = "ENDERECO",
    };

    private static RespostaDaInscricaoRecord RespostaDaPessoa(OcorrenciaDeGrupoDaInscricaoRecord pessoa) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = pessoa.InscricaoId,
        OcorrenciaId = pessoa.Id,
        PreenchimentoId = pessoa.PreenchimentoId,
        DadoCodigo = "DADO",
    };

    private static MonolitoDbContext CriarContexto() => new(new DbContextOptionsBuilder<MonolitoDbContext>()
        .UseNpgsql("Host=sem-conexao;Database=modelo").Options);

    private static RespostaDaInscricaoRecord Resposta(Guid preenchimento, string codigo) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = Guid.NewGuid(),
        PreenchimentoId = preenchimento,
        DadoCodigo = codigo,
    };

    private static OcorrenciaDeGrupoDaInscricaoRecord Pessoa(Guid preenchimento) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = Guid.NewGuid(),
        PreenchimentoId = preenchimento,
        GrupoCodigo = "FAMILIA",
        MembroId = "pessoa-1",
    };
}
